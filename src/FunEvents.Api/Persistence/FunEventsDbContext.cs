using FunEvents.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Api.Persistence;

/// <summary>
/// The database mapping. It lives outside the core: the domain classes have no EF Core attributes.
/// </summary>
public sealed class FunEventsDbContext(DbContextOptions<FunEventsDbContext> options) : DbContext(options)
{
    public DbSet<Event> Events => Set<Event>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Event>(e =>
        {
            // Safety net: even a bug in the code cannot make the seats go below zero.
            e.ToTable("events", t => t.HasCheckConstraint("ck_events_available_seats", "\"AvailableSeats\" >= 0"));
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Venue).HasMaxLength(200);
            e.Property(x => x.Price).HasPrecision(10, 2);
            e.Property(x => x.Currency).HasMaxLength(3);
        });

        modelBuilder.Entity<User>(u =>
        {
            u.ToTable("users");
            u.HasKey(x => x.Code);
            u.Property(x => x.Code).HasMaxLength(32);
            u.Property(x => x.Name).HasMaxLength(200);
            u.Property(x => x.Email).HasMaxLength(320);
        });

        modelBuilder.Entity<Reservation>(r =>
        {
            r.ToTable("reservations");
            r.HasKey(x => x.Id);
            r.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            r.Property(x => x.Channel).HasConversion<string>().HasMaxLength(16);
            r.Property(x => x.TotalPrice).HasPrecision(10, 2);
            r.Property(x => x.Currency).HasMaxLength(3);
            r.Property(x => x.IdempotencyKey).HasMaxLength(100);
            r.Property(x => x.PaymentReference).HasMaxLength(100);

            // The database refuses a second reservation with the same key, even if two arrive together.
            r.HasIndex(x => x.IdempotencyKey).IsUnique();

            // Lets the expiry job find old holds quickly.
            r.HasIndex(x => new { x.Status, x.ExpiresAt });

            r.HasOne<Event>().WithMany().HasForeignKey(x => x.EventCode);
            r.HasOne<User>().WithMany().HasForeignKey(x => x.UserCode);
        });
    }
}
