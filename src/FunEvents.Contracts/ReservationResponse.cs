namespace FunEvents.Contracts;

/// <param name="Status">Held, Confirmed, Cancelled or Expired.</param>
public sealed record ReservationResponse(
    Guid Id,
    string EventCode,
    string UserCode,
    int Quantity,
    string Status,
    string Channel,
    decimal TotalPrice,
    string Currency,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    string? PaymentReference);
