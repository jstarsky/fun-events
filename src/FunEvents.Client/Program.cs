using FunEvents.Client;
using FunEvents.Contracts;

// Console client for testing: reserves tickets for an event through the FunEvents API.
// dotnet run --project src/FunEvents.Client -- --event ROCK-2027 --user U-1001 --quantity 2

var options = ClientOptions.Parse(args);
using var http = new HttpClient { BaseAddress = options.ApiUrl, Timeout = TimeSpan.FromSeconds(10) };
var api = new FunEventsApiClient(http);

Console.WriteLine("FunEvents - ticket reservation");
Console.WriteLine();

var eventCode = options.EventCode ?? Ask("Event code (e.g. ROCK-2027): ");
var ev = await api.GetEventAsync(eventCode);
if (!ev.IsSuccess)
{
    return Fail(ev.Error);
}

Console.WriteLine($"{ev.Value!.Name} - {ev.Value.Venue}");
Console.WriteLine($"{ev.Value.StartsAt:yyyy-MM-dd HH:mm} UTC | {ev.Value.Price:0.00} {ev.Value.Currency} per ticket | {ev.Value.AvailableSeats} of {ev.Value.Capacity} seats available");
Console.WriteLine();

var userCode = options.UserCode ?? Ask("User code (e.g. U-1001): ");
var quantity = options.Quantity ?? AskNumber("How many tickets? ");

var reserved = await api.ReserveAsync(eventCode, new ReserveTicketsRequest(userCode, quantity, options.Channel));
if (!reserved.IsSuccess)
{
    return Fail(reserved.Error);
}

var reservation = reserved.Value!;
Console.WriteLine($"Reserved {reservation.Quantity} ticket(s) for {reservation.TotalPrice:0.00} {reservation.Currency}.");
Console.WriteLine($"Reservation {reservation.Id} is {reservation.Status} until {reservation.ExpiresAt.ToLocalTime():HH:mm:ss}.");
Console.WriteLine();

var answer = Ask("Pay now? [y] pay, [c] cancel, anything else = keep the hold: ").ToLowerInvariant();
if (answer == "y")
{
    var confirmed = await api.ConfirmAsync(reservation.Id);
    if (!confirmed.IsSuccess)
    {
        return Fail(confirmed.Error);
    }

    Console.WriteLine($"Paid. Reservation is {confirmed.Value!.Status}. Payment reference: {confirmed.Value.PaymentReference}");
}
else if (answer == "c")
{
    var cancelled = await api.CancelAsync(reservation.Id);
    if (!cancelled.IsSuccess)
    {
        return Fail(cancelled.Error);
    }

    Console.WriteLine($"Reservation is {cancelled.Value!.Status}. The seats are free again.");
}
else
{
    Console.WriteLine("The seats stay held. If they are not paid in time, they are released automatically.");
}

return 0;

static string Ask(string question)
{
    while (true)
    {
        Console.Write(question);
        var value = Console.ReadLine()?.Trim();
        if (!string.IsNullOrEmpty(value))
        {
            return value;
        }
    }
}

static int AskNumber(string question)
{
    while (true)
    {
        if (int.TryParse(Ask(question), out var number))
        {
            return number;
        }

        Console.WriteLine("Please type a number.");
    }
}

static int Fail(string? error)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"Error: {error}");
    Console.ResetColor();
    return 1;
}
