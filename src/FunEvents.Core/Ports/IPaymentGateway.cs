namespace FunEvents.Core.Ports;

/// <summary>
/// What we ask the payment provider (PSP) to charge. The reservation id is also the
/// idempotency key at the provider, so a retried charge never charges twice.
/// </summary>
public sealed record PaymentRequest(Guid ReservationId, string UserCode, decimal Amount, string Currency);

public sealed record PaymentResult(bool Approved, string? Reference, string? DeclineReason)
{
    public static PaymentResult Success(string reference) => new(true, reference, null);

    public static PaymentResult Declined(string reason) => new(false, null, reason);
}

/// <summary>
/// Port: talks to a payment provider. Adding a provider (Stripe, Adyen, Redsys…)
/// means writing a new adapter. The core does not change.
/// </summary>
public interface IPaymentGateway
{
    Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken ct);

    /// <summary>Cancels a payment we could not use, so the buyer is not charged.</summary>
    Task VoidAsync(string paymentReference, CancellationToken ct);
}
