using FunEvents.Contracts;
using FunEvents.Core.Domain;
using FunEvents.Core.Ports;
using FunEvents.Core.UseCases;
using Microsoft.AspNetCore.Mvc;

namespace FunEvents.Api.Http;

public static class ReservationEndpoints
{
    public static IEndpointRouteBuilder MapReservationEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Reservations");

        api.MapPost("/events/{code}/reservations", async (
            string code,
            ReserveTicketsRequest request,
            [FromHeader(Name = ApiHeaders.IdempotencyKey)] string? idempotencyKey,
            ReserveTickets reserveTickets,
            CancellationToken ct) =>
        {
            if (!TryParseChannel(request.Channel, out var channel))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    detail: $"Unknown channel '{request.Channel}'. Use Online, BoxOffice or Partner.");
            }

            var command = new ReserveTicketsCommand(code, request.UserCode, request.Quantity, channel, idempotencyKey);
            var result = await reserveTickets.ExecuteAsync(command, ct);
            if (!result.IsSuccess)
            {
                return result.Error.ToProblem();
            }

            var response = result.Value.Reservation.ToResponse();
            return result.Value.IsReplay
                ? Results.Ok(response) // same request again: same answer, nothing new created
                : Results.Created($"/api/reservations/{response.Id}", response);
        });

        api.MapGet("/reservations/{id:guid}", async (Guid id, IReservationRepository repository, CancellationToken ct) =>
            await repository.GetByIdAsync(id, ct) is { } reservation
                ? Results.Ok(reservation.ToResponse())
                : Errors.ReservationNotFound(id).ToProblem());

        api.MapPost("/reservations/{id:guid}/confirm", async (Guid id, ConfirmReservation confirm, CancellationToken ct) =>
        {
            var result = await confirm.ExecuteAsync(id, ct);
            return result.IsSuccess ? Results.Ok(result.Value.ToResponse()) : result.Error.ToProblem();
        });

        api.MapPost("/reservations/{id:guid}/cancel", async (Guid id, CancelReservation cancel, CancellationToken ct) =>
        {
            var result = await cancel.ExecuteAsync(id, ct);
            return result.IsSuccess ? Results.Ok(result.Value.ToResponse()) : result.Error.ToProblem();
        });

        return app;
    }

    private static bool TryParseChannel(string? value, out SalesChannel channel)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            channel = SalesChannel.Online;
            return true;
        }

        return Enum.TryParse(value, ignoreCase: true, out channel) && Enum.IsDefined(channel);
    }
}
