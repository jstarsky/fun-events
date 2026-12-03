using FunEvents.Core.Ports;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Api.Persistence;

/// <summary>Adapter: the <see cref="IUserRepository"/> port with EF Core.</summary>
public sealed class EfUserRepository(FunEventsDbContext db) : IUserRepository
{
    public Task<bool> ExistsAsync(string code, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Code == code, ct);
}
