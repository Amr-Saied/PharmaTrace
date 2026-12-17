using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Infrastructure.Identity;

/// <summary>
/// Runs after the migrations ("dotnet ef database update"), not when the API starts.
/// So the running API never needs the Admin password.
/// </summary>
internal static class FirstAdmin
{
    public static void Create(DbContext db, IConfiguration configuration)
    {
        var email = configuration["FirstAdmin:Email"];
        var password = configuration["FirstAdmin:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)
            || db.Set<User>().IgnoreQueryFilters().Any(user => user.Role == Role.Admin))
        {
            return;
        }

        db.Add(User.CreateAdmin(Guid.CreateVersion7(), email, new Passwords().Hash(password)));
        db.SaveChanges();
    }
}
