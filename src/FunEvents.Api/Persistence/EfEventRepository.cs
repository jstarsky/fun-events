using FunEvents.Core.Domain;
using FunEvents.Core.Ports;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Api.Persistence;

/// <summary>Adapter: the <see cref="IEventRepository"/> port with EF Core.</summary>
public sealed class EfEventRepository(FunEventsDbContext db) : IEventRepository
{
    public async Task<IReadOnlyList<Event>> GetAllAsync(CancellationToken ct) =>
        await db.Events.AsNoTracking().OrderBy(e => e.StartsAt).ToListAsync(ct);

    public Task<Event?> GetByCodeAsync(string code, CancellationToken ct) =>
        db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Code == code, ct);
}
