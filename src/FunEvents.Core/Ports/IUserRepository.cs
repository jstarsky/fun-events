namespace FunEvents.Core.Ports;

/// <summary>Port: checks users. In a real system this could be an identity service.</summary>
public interface IUserRepository
{
    Task<bool> ExistsAsync(string code, CancellationToken ct);
}
