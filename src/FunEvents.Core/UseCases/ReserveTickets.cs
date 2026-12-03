using FunEvents.Core.Common;
using FunEvents.Core.Domain;
using FunEvents.Core.Ports;

namespace FunEvents.Core.UseCases;

public sealed record ReserveTicketsCommand(
    string EventCode,
    string UserCode,
    int Quantity,
    SalesChannel Channel,
    string? IdempotencyKey);

/// <param name="IsReplay">True when the same request was already done: we return the first reservation.</param>
public sealed record ReserveTicketsResult(Reservation Reservation, bool IsReplay);

/// <summary>Holds seats of an event for a user, without ever selling more seats than exist.</summary>
public sealed class ReserveTickets(
    IEventRepository events,
    IUserRepository users,
    IReservationRepository reservations,
    ReservationPolicy policy,
    TimeProvider clock)
{
    public async Task<Result<ReserveTicketsResult>> ExecuteAsync(ReserveTicketsCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.UserCode))
        {
            return Errors.Required("userCode");
        }

        if (policy.CheckQuantity(command.Quantity) is { } invalidQuantity)
        {
            return invalidQuantity;
        }

        // A retry of a request we already did: answer with the first reservation, do not reserve again.
        if (command.IdempotencyKey is { } key && await reservations.GetByIdempotencyKeyAsync(key, ct) is { } previous)
        {
            return Replay(previous, command);
        }

        var ev = await events.GetByCodeAsync(command.EventCode, ct);
        if (ev is null)
        {
            return Errors.EventNotFound(command.EventCode);
        }

        if (!await users.ExistsAsync(command.UserCode, ct))
        {
            return Errors.UserNotFound(command.UserCode);
        }

        var now = clock.GetUtcNow();
        if (ev.HasStarted(now))
        {
            return Errors.EventAlreadyStarted(ev.Code);
        }

        var hold = Reservation.Hold(
            ev, command.UserCode, command.Quantity, command.Channel, command.IdempotencyKey, now, policy.HoldDuration);

        // The real protection against overselling is here: the adapter takes the seats atomically.
        var outcome = await reservations.TryCreateHoldAsync(hold, ct);

        if (outcome == HoldOutcome.NotEnoughSeats)
        {
            return await NotEnoughSeatsAsync(ev.Code, ct);
        }

        if (outcome == HoldOutcome.DuplicateIdempotencyKey)
        {
            // The same request arrived twice at the same moment and the other one won.
            var winner = await reservations.GetByIdempotencyKeyAsync(command.IdempotencyKey!, ct);
            return Replay(winner!, command);
        }

        return new ReserveTicketsResult(hold, IsReplay: false);
    }

    private static Result<ReserveTicketsResult> Replay(Reservation previous, ReserveTicketsCommand command) =>
        previous.IsSameRequest(command.EventCode, command.UserCode, command.Quantity)
            ? new ReserveTicketsResult(previous, IsReplay: true)
            : Errors.IdempotencyKeyReused(command.IdempotencyKey!);

    private async Task<Error> NotEnoughSeatsAsync(string eventCode, CancellationToken ct)
    {
        // Read again to tell the buyer how many seats are left now.
        var ev = await events.GetByCodeAsync(eventCode, ct);
        return ev is null || ev.IsSoldOut
            ? Errors.SoldOut(eventCode)
            : Errors.NotEnoughSeats(eventCode, ev.AvailableSeats);
    }
}
