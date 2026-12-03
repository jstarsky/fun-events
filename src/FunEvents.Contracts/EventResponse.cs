namespace FunEvents.Contracts;

public sealed record EventResponse(
    string Code,
    string Name,
    string Venue,
    DateTimeOffset StartsAt,
    int Capacity,
    int AvailableSeats,
    decimal Price,
    string Currency);
