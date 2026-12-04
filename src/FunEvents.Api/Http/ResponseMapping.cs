using FunEvents.Contracts;
using FunEvents.Core.Common;
using FunEvents.Core.Domain;

namespace FunEvents.Api.Http;

/// <summary>Turns core objects into what the API returns.</summary>
public static class ResponseMapping
{
    public static EventResponse ToResponse(this Event e) => new(
        e.Code, e.Name, e.Venue, e.StartsAt, e.Capacity, e.AvailableSeats, e.Price, e.Currency);

    public static ReservationResponse ToResponse(this Reservation r) => new(
        r.Id, r.EventCode, r.UserCode, r.Quantity, r.Status.ToString(), r.Channel.ToString(),
        r.TotalPrice, r.Currency, r.CreatedAt, r.ExpiresAt, r.PaymentReference);

    /// <summary>A business error as an RFC 9457 Problem Details response with the right status code.</summary>
    public static IResult ToProblem(this Error error) => Results.Problem(
        statusCode: error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.PaymentDeclined => StatusCodes.Status402PaymentRequired,
            _ => StatusCodes.Status500InternalServerError,
        },
        detail: error.Message,
        extensions: new Dictionary<string, object?> { ["code"] = error.Code });
}
