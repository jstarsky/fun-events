using FunEvents.Core.Common;
using FunEvents.Core.Domain;
using FunEvents.Core.Ports;

namespace FunEvents.Core.UseCases;

/// <summary>Pays a held reservation and turns it into sold tickets.</summary>
public sealed class ConfirmReservation(
    IReservationRepository reservations,
    IPaymentGateway payments,
    TimeProvider clock)
{
    public async Task<Result<Reservation>> ExecuteAsync(Guid reservationId, CancellationToken ct = default)
    {
        var reservation = await reservations.GetByIdAsync(reservationId, ct);
        if (reservation is null)
        {
            return Errors.ReservationNotFound(reservationId);
        }

        // Already paid (for example, the client retried): return it again and never charge twice.
        if (reservation.Status == ReservationStatus.Confirmed)
        {
            return reservation;
        }

        if (reservation.CheckCanConfirm(clock.GetUtcNow()) is { } cannotConfirm)
        {
            return cannotConfirm;
        }

        var payment = await payments.ChargeAsync(
            new PaymentRequest(reservation.Id, reservation.UserCode, reservation.TotalPrice, reservation.Currency), ct);

        if (!payment.Approved)
        {
            // The hold stays: the buyer can try again with another card before it expires.
            return Errors.PaymentDeclined(payment.DeclineReason ?? "unknown reason");
        }

        reservation.MarkConfirmed(payment.Reference!);
        if (await reservations.TryConfirmAsync(reservation, ct))
        {
            return reservation;
        }

        // While we were charging, the hold expired or was cancelled: give the money back.
        await payments.VoidAsync(payment.Reference!, ct);
        return Errors.ReservationChanged(reservationId);
    }
}
