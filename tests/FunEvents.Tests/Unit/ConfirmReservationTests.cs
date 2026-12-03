using FunEvents.Core.Domain;
using FunEvents.Core.Ports;
using FunEvents.Core.UseCases;
using Microsoft.Extensions.Time.Testing;

namespace FunEvents.Tests.Unit;

/// <summary>
/// The payment logic, tested with fake adapters: no web server, no database.
/// This is what the hexagonal design buys us.
/// </summary>
public class ConfirmReservationTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
    private readonly InMemoryReservations _reservations = new();
    private readonly RecordingPayments _payments = new();

    private ConfirmReservation CreateUseCase() => new(_reservations, _payments, _clock);

    private Reservation AddHold(decimal pricePerTicket = 50m)
    {
        var ev = new Event("ROCK", "Rock", "Arena", _clock.GetUtcNow().AddDays(30), 100, pricePerTicket, "EUR");
        var hold = Reservation.Hold(ev, "U-1", 2, SalesChannel.Online, null, _clock.GetUtcNow(), TimeSpan.FromMinutes(10));
        _reservations.Add(hold);
        return hold;
    }

    [Fact]
    public async Task Confirming_charges_the_total_and_saves_the_payment_reference()
    {
        var hold = AddHold();

        var result = await CreateUseCase().ExecuteAsync(hold.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReservationStatus.Confirmed, result.Value.Status);
        Assert.Equal(100m, Assert.Single(_payments.Charges).Amount);
        Assert.NotNull(result.Value.PaymentReference);
    }

    [Fact]
    public async Task Confirming_twice_charges_only_once()
    {
        var hold = AddHold();

        await CreateUseCase().ExecuteAsync(hold.Id);
        var second = await CreateUseCase().ExecuteAsync(hold.Id);

        Assert.True(second.IsSuccess);
        Assert.Single(_payments.Charges);
    }

    [Fact]
    public async Task A_declined_payment_keeps_the_hold_so_the_buyer_can_try_again()
    {
        var hold = AddHold();
        _payments.Decline = true;

        var result = await CreateUseCase().ExecuteAsync(hold.Id);

        Assert.Equal("payment.declined", result.Error?.Code);
        Assert.Equal(ReservationStatus.Held, _reservations.Get(hold.Id).Status);
    }

    [Fact]
    public async Task An_expired_hold_is_not_charged()
    {
        var hold = AddHold();
        _clock.Advance(TimeSpan.FromMinutes(11));

        var result = await CreateUseCase().ExecuteAsync(hold.Id);

        Assert.Equal("reservation.expired", result.Error?.Code);
        Assert.Empty(_payments.Charges);
    }

    [Fact]
    public async Task If_the_hold_changed_while_paying_the_payment_is_voided()
    {
        var hold = AddHold();
        _reservations.FailNextConfirm = true; // e.g. the expiry job released it at the same moment

        var result = await CreateUseCase().ExecuteAsync(hold.Id);

        Assert.Equal("reservation.changed", result.Error?.Code);
        Assert.Equal(_payments.Charges.Single().Reference, Assert.Single(_payments.Voided));
    }

    private sealed class InMemoryReservations : IReservationRepository
    {
        private readonly Dictionary<Guid, Reservation> _items = [];

        public bool FailNextConfirm { get; set; }

        public void Add(Reservation reservation) => _items[reservation.Id] = reservation;

        public Reservation Get(Guid id) => _items[id];

        public Task<Reservation?> GetByIdAsync(Guid id, CancellationToken ct) =>
            Task.FromResult(_items.GetValueOrDefault(id));

        public Task<bool> TryConfirmAsync(Reservation reservation, CancellationToken ct)
        {
            if (FailNextConfirm)
            {
                FailNextConfirm = false;
                return Task.FromResult(false);
            }

            _items[reservation.Id] = reservation;
            return Task.FromResult(true);
        }

        public Task<Reservation?> GetByIdempotencyKeyAsync(string key, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<Reservation>> GetExpiredHoldsAsync(DateTimeOffset now, int max, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<HoldOutcome> TryCreateHoldAsync(Reservation hold, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> TryReleaseAsync(Reservation reservation, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class RecordingPayments : IPaymentGateway
    {
        public bool Decline { get; set; }

        public List<(decimal Amount, string Reference)> Charges { get; } = [];

        public List<string> Voided { get; } = [];

        public Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken ct)
        {
            if (Decline)
            {
                return Task.FromResult(PaymentResult.Declined("test"));
            }

            var reference = $"PAY-{Charges.Count + 1}";
            Charges.Add((request.Amount, reference));
            return Task.FromResult(PaymentResult.Success(reference));
        }

        public Task VoidAsync(string paymentReference, CancellationToken ct)
        {
            Voided.Add(paymentReference);
            return Task.CompletedTask;
        }
    }
}
