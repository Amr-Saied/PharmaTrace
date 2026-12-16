namespace PharmaTrace.Domain.Identity;

public sealed class User
{
    public User(Guid id, string email, string passwordHash, Role role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        Id = id;
        Email = email.Trim();
        PasswordHash = passwordHash;
        Role = role;
    }

    public Guid Id { get; private set; }

    public string Email { get; private set; }

    public string PasswordHash { get; private set; }

    public Role Role { get; private set; }
}
