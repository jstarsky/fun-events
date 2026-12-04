namespace FunEvents.Contracts;

/// <param name="Channel">Online (default), BoxOffice or Partner.</param>
public sealed record ReserveTicketsRequest(string UserCode, int Quantity, string? Channel = null);
