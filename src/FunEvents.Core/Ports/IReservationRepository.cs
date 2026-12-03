using FunEvents.Core.Domain;

namespace FunEvents.Core.Ports;

public enum HoldOutcome
{
    Created,
    NotEnoughSeats,
    DuplicateIdempotencyKey,
}

/// <summary>
/// Port: stores reservations. Every write is all-or-nothing, so the seats of an event
/// and its reservations always agree, even with many buyers at the same time.
/// </summary>
public interface IReservationRepository
{
    Task<Reservation?> GetByIdAsync(Guid id, CancellationToken ct);

    Task<Reservation?> GetByIdempotencyKeyAsync(string key, CancellationToken ct);

    Task<IReadOnlyList<Reservation>> GetExpiredHoldsAsync(DateTimeOffset now, int max, CancellationToken ct);

    /// <summary>Takes the seats and saves the hold, both or neither.</summary>
    Task<HoldOutcome> TryCreateHoldAsync(Reservation hold, CancellationToken ct);

    /// <summary>Saves the confirmation only if the reservation is still Held. False if it changed meanwhile.</summary>
    Task<bool> TryConfirmAsync(Reservation reservation, CancellationToken ct);

    /// <summary>Saves a cancel or an expiry and gives the seats back, only if it is still Held.</summary>
    Task<bool> TryReleaseAsync(Reservation reservation, CancellationToken ct);
}
