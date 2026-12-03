namespace FunEvents.Core.Domain;

/// <summary>A customer who can buy tickets.</summary>
public sealed class User
{
    private User()
    {
        // Used by EF Core to load the entity.
    }

    public User(string code, string name, string email)
    {
        Code = code;
        Name = name;
        Email = email;
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;
}
