using FunEvents.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Api.Persistence;

/// <summary>Creates the database and the demo data when the API starts.</summary>
public static class DatabaseSetup
{
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FunEventsDbContext>();

        // Prototype: create the tables from the model. A real system would use EF Core migrations.
        await db.Database.EnsureCreatedAsync(ct);

        if (await db.Events.AnyAsync(ct))
        {
            return;
        }

        db.Events.AddRange(
            new Event("ROCK-2027", "Rock in the Park", "Parc del Fòrum, Barcelona", Utc(2027, 6, 20, 20), 500, 65.00m, "EUR"),
            new Event("HAMLET-2027", "Hamlet", "Teatre Grec, Barcelona", Utc(2027, 3, 12, 19), 120, 35.00m, "EUR"),
            new Event("JAZZ-2027", "Late Night Jazz", "Jamboree, Barcelona", Utc(2027, 2, 5, 22), 10, 25.00m, "EUR"),
            new Event("SOLDOUT-2027", "Sold-out Show", "Palau Sant Jordi, Barcelona", Utc(2027, 4, 1, 21), 200, 80.00m, "EUR", availableSeats: 0),
            new Event("GALA-2026", "New Year Gala (past)", "Liceu, Barcelona", Utc(2026, 1, 1, 20), 100, 50.00m, "EUR"));

        db.Users.AddRange(
            new User("U-1001", "Ana García", "ana@example.com"),
            new User("U-1002", "John Smith", "john@example.com"),
            new User("U-1003", "Marie Dubois", "marie@example.com"));

        await db.SaveChangesAsync(ct);
    }

    private static DateTimeOffset Utc(int year, int month, int day, int hour) =>
        new(year, month, day, hour, 0, 0, TimeSpan.Zero);
}
