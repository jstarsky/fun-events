using FunEvents.Core.Domain;

namespace FunEvents.Tests.Unit;

public class ReservationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Event Concert = new("ROCK", "Rock", "Arena", Now.AddDays(30), 100, 65m, "EUR");

    [Fact]
    public void Hold_fixes_the_price_and_the_expiry()
    {
        var hold = Reservation.Hold(Concert, "U-1", 3, SalesChannel.Online, null, Now, TimeSpan.FromMinutes(10));

        Assert.Equal(ReservationStatus.Held, hold.Status);
        Assert.Equal(195m, hold.TotalPrice);
        Assert.Equal("EUR", hold.Currency);
        Assert.Equal(Now.AddMinutes(10), hold.ExpiresAt);
    }

    [Fact]
    public void A_hold_cannot_be_confirmed_after_it_expires()
    {
        var hold = Reservation.Hold(Concert, "U-1", 1, SalesChannel.Online, null, Now, TimeSpan.FromMinutes(10));

        Assert.Null(hold.CheckCanConfirm(Now.AddMinutes(9)));
        Assert.Equal("reservation.expired", hold.CheckCanConfirm(Now.AddMinutes(10))?.Code);
    }

    [Fact]
    public void Only_a_held_reservation_can_be_cancelled()
    {
        var hold = Reservation.Hold(Concert, "U-1", 1, SalesChannel.Online, null, Now, TimeSpan.FromMinutes(10));

        Assert.Null(hold.Cancel());
        Assert.Equal(ReservationStatus.Cancelled, hold.Status);
        Assert.Equal("reservation.invalid_status", hold.Cancel()?.Code);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(8, true)]
    [InlineData(9, false)]
    public void Quantity_must_be_between_1_and_the_maximum(int quantity, bool valid)
    {
        var policy = new ReservationPolicy { MaxTicketsPerReservation = 8 };

        Assert.Equal(valid, policy.CheckQuantity(quantity) is null);
    }
}
