namespace FunEvents.Client;

/// <summary>The command line: --event ROCK-2027 --user U-1001 --quantity 2 [--channel Online] [--api http://...]</summary>
public sealed record ClientOptions(string? EventCode, string? UserCode, int? Quantity, string Channel, Uri ApiUrl)
{
    private const string DefaultApiUrl = "http://localhost:5080";

    public static ClientOptions Parse(string[] args)
    {
        string? Value(string name)
        {
            var index = Array.FindIndex(args, a => a.Equals($"--{name}", StringComparison.OrdinalIgnoreCase));
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        var apiUrl = Value("api") ?? Environment.GetEnvironmentVariable("FUNEVENTS_API_URL") ?? DefaultApiUrl;

        return new ClientOptions(
            EventCode: Value("event"),
            UserCode: Value("user"),
            Quantity: int.TryParse(Value("quantity"), out var quantity) ? quantity : null,
            Channel: Value("channel") ?? "Online",
            ApiUrl: new Uri(apiUrl));
    }
}
