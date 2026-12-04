using System.Net.Http.Json;
using FunEvents.Contracts;

namespace FunEvents.Client;

/// <summary>Either the API's answer or the error message it sent back.</summary>
public sealed record ApiResult<T>(T? Value, string? Error)
{
    public bool IsSuccess => Error is null;
}

/// <summary>Talks to the FunEvents API. Knows HTTP; the rest of the client does not.</summary>
public sealed class FunEventsApiClient(HttpClient http)
{
    private const int MaxAttempts = 3;

    public Task<ApiResult<EventResponse>> GetEventAsync(string code) =>
        SendAsync<EventResponse>(() => new HttpRequestMessage(HttpMethod.Get, $"api/events/{Uri.EscapeDataString(code)}"));

    /// <summary>
    /// One idempotency key per reservation attempt. If the network fails and we retry,
    /// the key is the same, so the API does not create a second reservation.
    /// </summary>
    public Task<ApiResult<ReservationResponse>> ReserveAsync(string eventCode, ReserveTicketsRequest request)
    {
        var idempotencyKey = Guid.NewGuid().ToString();
        return SendAsync<ReservationResponse>(() =>
        {
            var message = new HttpRequestMessage(HttpMethod.Post, $"api/events/{Uri.EscapeDataString(eventCode)}/reservations")
            {
                Content = JsonContent.Create(request),
            };
            message.Headers.Add(ApiHeaders.IdempotencyKey, idempotencyKey);
            return message;
        });
    }

    public Task<ApiResult<ReservationResponse>> ConfirmAsync(Guid reservationId) =>
        SendAsync<ReservationResponse>(() => new HttpRequestMessage(HttpMethod.Post, $"api/reservations/{reservationId}/confirm"));

    public Task<ApiResult<ReservationResponse>> CancelAsync(Guid reservationId) =>
        SendAsync<ReservationResponse>(() => new HttpRequestMessage(HttpMethod.Post, $"api/reservations/{reservationId}/cancel"));

    private async Task<ApiResult<T>> SendAsync<T>(Func<HttpRequestMessage> createRequest)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var response = await http.SendAsync(createRequest());
                if (response.IsSuccessStatusCode)
                {
                    return new ApiResult<T>(await response.Content.ReadFromJsonAsync<T>(), null);
                }

                var problem = await ReadProblemAsync(response);
                return new ApiResult<T>(default, problem);
            }
            catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException) && attempt < MaxAttempts)
            {
                // Network problem or timeout: wait a little and send the SAME request again.
                await Task.Delay(TimeSpan.FromMilliseconds(300 * attempt));
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                return new ApiResult<T>(default, $"Cannot reach the API at {http.BaseAddress}. Is it running? ({ex.Message})");
            }
        }
    }

    private static async Task<string> ReadProblemAsync(HttpResponseMessage response)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
            return problem?.Detail ?? problem?.Title ?? $"HTTP {(int)response.StatusCode}";
        }
        catch (System.Text.Json.JsonException)
        {
            return $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}";
        }
    }

    private sealed record ProblemBody(string? Title, string? Detail);
}
