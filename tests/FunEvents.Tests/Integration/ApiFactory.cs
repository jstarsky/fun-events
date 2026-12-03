using FunEvents.Api.Jobs;
using FunEvents.Api.Persistence;
using FunEvents.Core.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace FunEvents.Tests.Integration;

/// <summary>
/// Starts the real API in memory against a real PostgreSQL in a Docker container.
/// Real Postgres matters: the "never oversell" rule depends on how the database locks rows.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>A clock the tests can move forward, to test expiry without waiting 10 minutes.</summary>
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));

    public async Task InitializeAsync() => await _postgres.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:funeventsdb", _postgres.GetConnectionString());

        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);

            // The tests run the expiry use case themselves, at the moment they choose.
            var job = services.Single(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType == typeof(ExpireHoldsJob));
            services.Remove(job);
        });
    }

    /// <summary>Adds an event only this test uses, so tests do not affect each other.</summary>
    public async Task<string> CreateEventAsync(int seats, decimal price = 20m, int startsInDays = 30)
    {
        var code = $"T-{Guid.NewGuid():N}"[..12].ToUpperInvariant();

        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FunEventsDbContext>();
        db.Events.Add(new Event(code, "Test event", "Test venue", Clock.GetUtcNow().AddDays(startsInDays), seats, price, "EUR"));
        await db.SaveChangesAsync();

        return code;
    }
}

[CollectionDefinition(nameof(ApiCollection))]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;
