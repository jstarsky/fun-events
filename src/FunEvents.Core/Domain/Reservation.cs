using FunEvents.Core.Common;

namespace FunEvents.Core.Domain;

/// <summary>
/// Seats held for a user. They stay held until the reservation is paid (Confirmed),
/// cancelled, or expires.
/// </summary>
public sealed class Reservation
{
    private Reservation()
    {
        // Used by EF Core to load the entity.
    }

    public Guid Id { get; private set; }

    public string EventCode { get; private set; } = string.Empty;

    public string UserCode { get; private set; } = string.Empty;

    public int Quantity { get; private set; }

    public SalesChannel Channel { get; private set; }

    public ReservationStatus Status { get; private set; }

    public decimal TotalPrice { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Sent by the client so a retried request does not create a second reservation.</summary>
    public string? IdempotencyKey { get; private set; }

    /// <summary>The payment provider's id for the payment, once confirmed.</summary>
    public string? PaymentReference { get; private set; }

    /// <summary>Creates a new hold. The price is fixed now, so it cannot change while the buyer pays.</summary>
    public static Reservation Hold(
        Event ev,
        string userCode,
        int quantity,
        SalesChannel channel,
        string? idempotencyKey,
        DateTimeOffset now,
        TimeSpan holdDuration) => new()
        {
            Id = Guid.CreateVersion7(now),
            EventCode = ev.Code,
            UserCode = userCode,
            Quantity = quantity,
            Channel = channel,
            Status = ReservationStatus.Held,
            TotalPrice = ev.Price * quantity,
            Currency = ev.Currency,
            CreatedAt = now,
            ExpiresAt = now + holdDuration,
            IdempotencyKey = idempotencyKey,
        };

    public bool IsExpired(DateTimeOffset now) => Status == ReservationStatus.Held && now >= ExpiresAt;

    /// <summary>True when a retried request asks for exactly the same thing as this reservation.</summary>
    public bool IsSameRequest(string eventCode, string userCode, int quantity) =>
        EventCode == eventCode && UserCode == userCode && Quantity == quantity;

    public Error? CheckCanConfirm(DateTimeOffset now)
    {
        if (Status != ReservationStatus.Held)
        {
            return Errors.InvalidStatus(Id, Status, "confirmed");
        }

        return IsExpired(now) ? Errors.HoldExpired(Id) : null;
    }

    public void MarkConfirmed(string paymentReference)
    {
        EnsureHeld();
        Status = ReservationStatus.Confirmed;
        PaymentReference = paymentReference;
    }

    public Error? Cancel()
    {
        if (Status != ReservationStatus.Held)
        {
            return Errors.InvalidStatus(Id, Status, "cancelled");
        }

        Status = ReservationStatus.Cancelled;
        return null;
    }

    public void MarkExpired(DateTimeOffset now)
    {
        if (!IsExpired(now))
        {
            throw new InvalidOperationException($"Reservation '{Id}' has not expired yet.");
        }

        Status = ReservationStatus.Expired;
    }

    private void EnsureHeld()
    {
        if (Status != ReservationStatus.Held)
        {
            throw new InvalidOperationException($"Reservation '{Id}' is {Status}, not Held.");
        }
    }
}
