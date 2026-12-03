using FunEvents.Core.Domain;

namespace FunEvents.Core.Ports;

/// <summary>Port: reads events. Implemented by an adapter outside the core (EF Core + Postgres).</summary>
public interface IEventRepository
{
    Task<IReadOnlyList<Event>> GetAllAsync(CancellationToken ct);

    Task<Event?> GetByCodeAsync(string code, CancellationToken ct);
}
