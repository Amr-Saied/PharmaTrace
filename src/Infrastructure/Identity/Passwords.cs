using Microsoft.AspNetCore.Identity;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Infrastructure.Identity;

/// <summary>Uses the password hasher from ASP.NET Core Identity (PBKDF2, slow on purpose).</summary>
internal sealed class Passwords : IPasswords
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object NoUser = new();
    private static readonly string HashForNobody = Hasher.HashPassword(NoUser, "no user has this password");

    public string Hash(string password) => Hasher.HashPassword(NoUser, password);

    public bool Check(User? user, string password)
    {
        var result = Hasher.VerifyHashedPassword(NoUser, user?.PasswordHash ?? HashForNobody, password);

        return user is not null && result != PasswordVerificationResult.Failed;
    }
}
