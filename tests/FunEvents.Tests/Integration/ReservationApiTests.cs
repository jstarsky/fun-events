using System.Net;
using System.Net.Http.Json;
using FunEvents.Contracts;
using FunEvents.Core.UseCases;
using Microsoft.Extensions.DependencyInjection;

namespace FunEvents.Tests.Integration;

[Collection(nameof(ApiCollection))]
public class ReservationApiTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Reserving_holds_the_seats_and_returns_201()
    {
        var eventCode = await factory.CreateEventAsync(seats: 100, price: 30m);

        var response = await ReserveAsync(eventCode, "U-1001", 2);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reservation = await response.Content.ReadFromJsonAsync<ReservationResponse>();
        Assert.Equal("Held", reservation!.Status);
        Assert.Equal(60m, reservation.TotalPrice);
        Assert.Equal(98, (await GetEventAsync(eventCode)).AvailableSeats);
    }

    [Fact]
    public async Task Unknown_event_or_user_returns_404()
    {
        var eventCode = await factory.CreateEventAsync(seats: 10);

        Assert.Equal(HttpStatusCode.NotFound, (await ReserveAsync("NOPE", "U-1001", 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReserveAsync(eventCode, "U-9999", 1)).StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public async Task Invalid_quantity_returns_400(int quantity)
    {
        var eventCode = await factory.CreateEventAsync(seats: 10);

        Assert.Equal(HttpStatusCode.BadRequest, (await ReserveAsync(eventCode, "U-1001", quantity)).StatusCode);
    }

    [Fact]
    public async Task Unknown_channel_returns_400()
    {
        var eventCode = await factory.CreateEventAsync(seats: 10);

        var response = await ReserveAsync(eventCode, "U-1001", 1, channel: "Carrier pigeon");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Sold_out_or_past_events_return_409()
    {
        Assert.Equal(HttpStatusCode.Conflict, (await ReserveAsync("SOLDOUT-2027", "U-1001", 1)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ReserveAsync("GALA-2026", "U-1001", 1)).StatusCode);
    }

    [Fact]
    public async Task Asking_for_more_seats_than_left_returns_409_with_the_seats_left()
    {
        var eventCode = await factory.CreateEventAsync(seats: 3);
        await ReserveAsync(eventCode, "U-1001", 1);

        var response = await ReserveAsync(eventCode, "U-1002", 5);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Only 2 seat(s) left", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Same_idempotency_key_twice_creates_only_one_reservation()
    {
        var eventCode = await factory.CreateEventAsync(seats: 10);
        var key = Guid.NewGuid().ToString();

        var first = await ReserveAsync(eventCode, "U-1001", 2, key);
        var retry = await ReserveAsync(eventCode, "U-1001", 2, key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(
            (await first.Content.ReadFromJsonAsync<ReservationResponse>())!.Id,
            (await retry.Content.ReadFromJsonAsync<ReservationResponse>())!.Id);
        Assert.Equal(8, (await GetEventAsync(eventCode)).AvailableSeats);
    }

    [Fact]
    public async Task Same_idempotency_key_with_a_different_request_returns_409()
    {
        var eventCode = await factory.CreateEventAsync(seats: 10);
        var key = Guid.NewGuid().ToString();
        await ReserveAsync(eventCode, "U-1001", 2, key);

        var response = await ReserveAsync(eventCode, "U-1001", 3, key);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Thirty_buyers_at_the_same_time_for_ten_seats_exactly_ten_succeed()
    {
        var eventCode = await factory.CreateEventAsync(seats: 10);
        string[] users = ["U-1001", "U-1002", "U-1003"];

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 30).Select(i => ReserveAsync(eventCode, users[i % 3], 1)));

        Assert.Equal(10, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(20, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(0, (await GetEventAsync(eventCode)).AvailableSeats);
    }

    [Fact]
    public async Task Confirming_pays_the_reservation_and_a_second_confirm_does_not_pay_again()
    {
        var reservation = await CreateHoldAsync(quantity: 2);

        var first = await _client.PostAsync($"/api/reservations/{reservation.Id}/confirm", null);
        var second = await _client.PostAsync($"/api/reservations/{reservation.Id}/confirm", null);

        var confirmed = await first.Content.ReadFromJsonAsync<ReservationResponse>();
        Assert.Equal("Confirmed", confirmed!.Status);
        Assert.NotNull(confirmed.PaymentReference);
        Assert.Equal(confirmed.PaymentReference, (await second.Content.ReadFromJsonAsync<ReservationResponse>())!.PaymentReference);
    }

    [Fact]
    public async Task A_declined_payment_returns_402_and_keeps_the_hold()
    {
        var eventCode = await factory.CreateEventAsync(seats: 10, price: 600m); // 2 x 600 is above the fake card limit
        var reservation = await (await ReserveAsync(eventCode, "U-1001", 2)).Content.ReadFromJsonAsync<ReservationResponse>();

        var response = await _client.PostAsync($"/api/reservations/{reservation!.Id}/confirm", null);

        Assert.Equal(HttpStatusCode.PaymentRequired, response.StatusCode);
        Assert.Equal("Held", (await GetReservationAsync(reservation.Id)).Status);
    }

    [Fact]
    public async Task Confirming_after_the_hold_expired_returns_409()
    {
        var reservation = await CreateHoldAsync(quantity: 1);
        factory.Clock.Advance(TimeSpan.FromMinutes(11));

        var response = await _client.PostAsync($"/api/reservations/{reservation.Id}/confirm", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Cancelling_gives_the_seats_back()
    {
        var eventCode = await factory.CreateEventAsync(seats: 10);
        var reservation = await (await ReserveAsync(eventCode, "U-1001", 4)).Content.ReadFromJsonAsync<ReservationResponse>();

        var cancel = await _client.PostAsync($"/api/reservations/{reservation!.Id}/cancel", null);
        var cancelAgain = await _client.PostAsync($"/api/reservations/{reservation.Id}/cancel", null);

        Assert.Equal("Cancelled", (await cancel.Content.ReadFromJsonAsync<ReservationResponse>())!.Status);
        Assert.Equal(HttpStatusCode.Conflict, cancelAgain.StatusCode);
        Assert.Equal(10, (await GetEventAsync(eventCode)).AvailableSeats);
    }

    [Fact]
    public async Task Expired_holds_are_released()
    {
        var eventCode = await factory.CreateEventAsync(seats: 10);
        var reservation = await (await ReserveAsync(eventCode, "U-1001", 3)).Content.ReadFromJsonAsync<ReservationResponse>();
        factory.Clock.Advance(TimeSpan.FromMinutes(11));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ExpireHolds>().ExecuteAsync();
        }

        Assert.Equal("Expired", (await GetReservationAsync(reservation!.Id)).Status);
        Assert.Equal(10, (await GetEventAsync(eventCode)).AvailableSeats);
    }

    [Fact]
    public async Task Unknown_reservation_returns_404()
    {
        var response = await _client.GetAsync($"/api/reservations/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private Task<HttpResponseMessage> ReserveAsync(
        string eventCode, string userCode, int quantity, string? idempotencyKey = null, string? channel = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/events/{eventCode}/reservations")
        {
            Content = JsonContent.Create(new ReserveTicketsRequest(userCode, quantity, channel)),
        };
        if (idempotencyKey is not null)
        {
            request.Headers.Add(ApiHeaders.IdempotencyKey, idempotencyKey);
        }

        return _client.SendAsync(request);
    }

    private async Task<ReservationResponse> CreateHoldAsync(int quantity)
    {
        var eventCode = await factory.CreateEventAsync(seats: 10);
        var response = await ReserveAsync(eventCode, "U-1001", quantity);
        return (await response.Content.ReadFromJsonAsync<ReservationResponse>())!;
    }

    private async Task<EventResponse> GetEventAsync(string code) =>
        (await _client.GetFromJsonAsync<EventResponse>($"/api/events/{code}"))!;

    private async Task<ReservationResponse> GetReservationAsync(Guid id) =>
        (await _client.GetFromJsonAsync<ReservationResponse>($"/api/reservations/{id}"))!;
}
