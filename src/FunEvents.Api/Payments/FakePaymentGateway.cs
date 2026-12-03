using FunEvents.Core.Ports;
using Microsoft.Extensions.Options;

namespace FunEvents.Api.Payments;

public sealed class FakePaymentOptions
{
    /// <summary>Charges above this amount are declined, to try the "payment declined" path.</summary>
    public decimal DeclineAbove { get; init; } = 1000m;
}

/// <summary>
/// Adapter: a pretend payment provider for the prototype. A real one (Stripe, Adyen, Redsys…)
/// would be another class with the same interface. Nothing else changes.
/// </summary>
public sealed class FakePaymentGateway(IOptions<FakePaymentOptions> options, ILogger<FakePaymentGateway> logger)
    : IPaymentGateway
{
    public Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken ct)
    {
        if (request.Amount > options.Value.DeclineAbove)
        {
            logger.LogInformation("Payment for reservation {ReservationId} declined", request.ReservationId);
            return Task.FromResult(PaymentResult.Declined("amount above the card limit (simulated)."));
        }

        var reference = $"PAY-{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        logger.LogInformation(
            "Payment {PaymentReference} approved for reservation {ReservationId}: {Amount} {Currency}",
            reference, request.ReservationId, request.Amount, request.Currency);

        return Task.FromResult(PaymentResult.Success(reference));
    }

    public Task VoidAsync(string paymentReference, CancellationToken ct)
    {
        logger.LogWarning("Payment {PaymentReference} voided", paymentReference);
        return Task.CompletedTask;
    }
}
