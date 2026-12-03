using FunEvents.Core.Common;

namespace FunEvents.Core.Domain;

/// <summary>The business limits of a reservation. Read from configuration ("Reservations" section).</summary>
public sealed class ReservationPolicy
{
    public int MaxTicketsPerReservation { get; init; } = 8;

    /// <summary>How long seats stay held while the buyer pays.</summary>
    public TimeSpan HoldDuration { get; init; } = TimeSpan.FromMinutes(10);

    public Error? CheckQuantity(int quantity) =>
        quantity < 1 || quantity > MaxTicketsPerReservation
            ? Errors.InvalidQuantity(MaxTicketsPerReservation)
            : null;
}
