using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Common;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Messaging;

internal sealed class DoneRequests(PharmaTraceDbContext db, ICurrentUser currentUser, TimeProvider time) : IDoneRequests
{
    private Guid UserId => currentUser.Id ?? throw new InvalidOperationException("A request key needs a user.");

    public Task<bool> WasDoneAsync(Guid key, string target, CancellationToken cancellationToken)
    {
        var userId = UserId;
        return db.IdempotencyKeys.AsNoTracking().AnyAsync(
            done => done.UserId == userId && done.Key == key && done.Target == target, cancellationToken);
    }

    // The primary key is the user and the key, so the same request twice at once is saved only once.
    public void Remember(Guid key, string target) =>
        db.IdempotencyKeys.Add(new IdempotencyKey(UserId, key, target, time.GetUtcNow()));
}
