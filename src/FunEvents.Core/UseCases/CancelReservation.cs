using FunEvents.Core.Common;
using FunEvents.Core.Domain;
using FunEvents.Core.Ports;

namespace FunEvents.Core.UseCases;

/// <summary>Cancels a held reservation and gives its seats back to the event.</summary>
public sealed class CancelReservation(IReservationRepository reservations)
{
    public async Task<Result<Reservation>> ExecuteAsync(Guid reservationId, CancellationToken ct = default)
    {
        var reservation = await reservations.GetByIdAsync(reservationId, ct);
        if (reservation is null)
        {
            return Errors.ReservationNotFound(reservationId);
        }

        if (reservation.Cancel() is { } cannotCancel)
        {
            return cannotCancel;
        }

        return await reservations.TryReleaseAsync(reservation, ct)
            ? reservation
            : Errors.ReservationChanged(reservationId);
    }
}
