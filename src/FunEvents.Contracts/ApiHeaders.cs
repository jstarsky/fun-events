namespace FunEvents.Contracts;

public static class ApiHeaders
{
    /// <summary>Send the same value when you retry a request, so it is done only once.</summary>
    public const string IdempotencyKey = "Idempotency-Key";
}
