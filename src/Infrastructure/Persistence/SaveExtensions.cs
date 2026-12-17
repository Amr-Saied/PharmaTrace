using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;

namespace PharmaTrace.Infrastructure.Persistence;

internal static class SaveExtensions
{
    /// <summary>Saves all changes together. The database decides, so it is also right for two requests at once.</summary>
    public static async Task<SaveStatus> TrySaveAsync(this DbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return SaveStatus.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            return SaveStatus.ChangedByAnother;
        }
        // SQL Server errors for a value that already exists in a unique index.
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return SaveStatus.AlreadyExists;
        }
    }
}
