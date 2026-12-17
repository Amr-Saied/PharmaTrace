using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Identity;

internal sealed class IdentityStore(PharmaTraceDbContext db) : IIdentityStore
{
    // Nobody is signed in yet, so the company filter would hide every user.
    private IQueryable<User> UsersBeforeSignIn =>
        db.Users.IgnoreQueryFilters().AsNoTracking().Include(user => user.Company);

    public Task<User?> FindUserByEmailAsync(string email, CancellationToken cancellationToken) =>
        UsersBeforeSignIn.SingleOrDefaultAsync(user => user.Email == email, cancellationToken);

    public Task<User?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        UsersBeforeSignIn.SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task SavePasswordAsync(User user, CancellationToken cancellationToken) =>
        db.Users.IgnoreQueryFilters()
            .Where(saved => saved.Id == user.Id)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(saved => saved.PasswordHash, user.PasswordHash)
                    .SetProperty(saved => saved.MustChangePassword, user.MustChangePassword),
                cancellationToken);

    public Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

    public async Task AddRefreshTokenAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> ReplaceRefreshTokenAsync(
        Guid oldTokenId, RefreshToken newToken, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // The database decides who is first: only one request can change RevokedAt from null.
        var changed = await db.RefreshTokens
            .Where(token => token.Id == oldTokenId && token.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(token => token.RevokedAt, now), cancellationToken);

        if (changed == 0)
        {
            return false;
        }

        db.RefreshTokens.Add(newToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public Task RevokeRefreshTokenAsync(Guid tokenId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(token => token.Id == tokenId && token.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(token => token.RevokedAt, now), cancellationToken);

    public Task RevokeAllRefreshTokensAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(token => token.RevokedAt, now), cancellationToken);
}
