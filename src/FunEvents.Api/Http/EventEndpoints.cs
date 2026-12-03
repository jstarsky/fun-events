using FunEvents.Core.Domain;
using FunEvents.Core.Ports;

namespace FunEvents.Api.Http;

public static class EventEndpoints
{
    public static IEndpointRouteBuilder MapEventEndpoints(this IEndpointRouteBuilder app)
    {
        var events = app.MapGroup("/api/events").WithTags("Events");

        // Reads have no business rules, so they use the port directly (no use case needed).
        events.MapGet("/", async (IEventRepository repository, CancellationToken ct) =>
        {
            var all = await repository.GetAllAsync(ct);
            return Results.Ok(all.Select(e => e.ToResponse()));
        });

        events.MapGet("/{code}", async (string code, IEventRepository repository, CancellationToken ct) =>
            await repository.GetByCodeAsync(code, ct) is { } ev
                ? Results.Ok(ev.ToResponse())
                : Errors.EventNotFound(code).ToProblem());

        return app;
    }
}
