namespace FunEvents.Core.Domain;

/// <summary>Something FunEvents sells tickets for: a concert, a play…</summary>
public sealed class Event
{
    private Event()
    {
        // Used by EF Core to load the entity.
    }

    public Event(
        string code,
        string name,
        string venue,
        DateTimeOffset startsAt,
        int capacity,
        decimal price,
        string currency,
        int? availableSeats = null)
    {
        Code = code;
        Name = name;
        Venue = venue;
        StartsAt = startsAt;
        Capacity = capacity;
        AvailableSeats = availableSeats ?? capacity;
        Price = price;
        Currency = currency;
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Venue { get; private set; } = string.Empty;

    public DateTimeOffset StartsAt { get; private set; }

    public int Capacity { get; private set; }

    /// <summary>
    /// Seats nobody holds or has bought. Only the database changes it, with one atomic
    /// update per reservation, so two buyers can never take the same seat.
    /// </summary>
    public int AvailableSeats { get; private set; }

    public decimal Price { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public bool IsSoldOut => AvailableSeats == 0;

    public bool HasStarted(DateTimeOffset now) => StartsAt <= now;
}
