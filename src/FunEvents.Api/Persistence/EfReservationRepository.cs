using FunEvents.Core.Domain;
using FunEvents.Core.Ports;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FunEvents.Api.Persistence;

/// <summary>
/// Adapter: the <see cref="IReservationRepository"/> port with EF Core and PostgreSQL.
/// The rule "never sell more seats than exist" is kept here, by the database itself.
/// </summary>
public sealed class EfReservationRepository(FunEventsDbContext db) : IReservationRepository
{
    public Task<Reservation?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Reservations.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<Reservation?> GetByIdempotencyKeyAsync(string key, CancellationToken ct) =>
        db.Reservations.AsNoTracking().FirstOrDefaultAsync(r => r.IdempotencyKey == key, ct);

    public async Task<IReadOnlyList<Reservation>> GetExpiredHoldsAsync(DateTimeOffset now, int max, CancellationToken ct) =>
        await db.Reservations.AsNoTracking()
            .Where(r => r.Status == ReservationStatus.Held && r.ExpiresAt <= now)
            .OrderBy(r => r.ExpiresAt)
            .Take(max)
            .ToListAsync(ct);

    public Task<HoldOutcome> TryCreateHoldAsync(Reservation hold, CancellationToken ct) =>
        InTransactionAsync(async () =>
        {
            // ONE atomic SQL statement: "subtract N seats only if at least N are available".
            //   UPDATE events SET "AvailableSeats" = "AvailableSeats" - N
            //   WHERE "Code" = @code AND "AvailableSeats" >= N
            // Postgres locks the row, so concurrent buyers wait their turn and each one sees the
            // seats the previous one left. 0 rows updated = not enough seats.
            var updated = await db.Events
                .Where(e => e.Code == hold.EventCode && e.AvailableSeats >= hold.Quantity)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.AvailableSeats, e => e.AvailableSeats - hold.Quantity), ct);

            if (updated == 0)
            {
                return (HoldOutcome.NotEnoughSeats, Commit: false);
            }

            db.Reservations.Add(hold);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Same idempotency key at the same time: the other request won. Rolling back gives the seats back.
                db.Entry(hold).State = EntityState.Detached;
                return (HoldOutcome.DuplicateIdempotencyKey, Commit: false);
            }

            return (HoldOutcome.Created, Commit: true);
        }, ct);

    public async Task<bool> TryConfirmAsync(Reservation reservation, CancellationToken ct)
    {
        // Only if it is still Held: an expiry or a cancel at the same moment makes this update 0 rows.
        var updated = await db.Reservations
            .Where(r => r.Id == reservation.Id && r.Status == ReservationStatus.Held)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, reservation.Status)
                .SetProperty(r => r.PaymentReference, reservation.PaymentReference), ct);

        return updated == 1;
    }

    public Task<bool> TryReleaseAsync(Reservation reservation, CancellationToken ct) =>
        InTransactionAsync(async () =>
        {
            var updated = await db.Reservations
                .Where(r => r.Id == reservation.Id && r.Status == ReservationStatus.Held)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, reservation.Status), ct);

            if (updated == 0)
            {
                return (false, Commit: false);
            }

            await db.Events
                .Where(e => e.Code == reservation.EventCode)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.AvailableSeats, e => e.AvailableSeats + reservation.Quantity), ct);

            return (true, Commit: true);
        }, ct);

    /// <summary>
    /// Runs the work in one transaction. The execution strategy retries the whole block if the
    /// connection fails for a moment (Aspire turns these retries on).
    /// </summary>
    private Task<T> InTransactionAsync<T>(Func<Task<(T Result, bool Commit)>> work, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear(); // a retry starts clean
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var (result, commit) = await work();
            if (commit)
            {
                await transaction.CommitAsync(ct);
            }

            return result;
        });
    }
}
