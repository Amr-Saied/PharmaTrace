using Microsoft.EntityFrameworkCore;

namespace PharmaTrace.Infrastructure.Persistence;

internal static class SequenceExtensions
{
    /// <summary>The next number from a database sequence. Two requests never get the same one.</summary>
    /// <param name="sequence">A constant from our own code, never a text from a user.</param>
    public static async Task<long> NextNumberAsync(
        this DbContext db, string sequence, CancellationToken cancellationToken)
    {
        // SQL Server does not allow a parameter for the name of a sequence.
#pragma warning disable EF1002
        var query = db.Database.SqlQueryRaw<long>($"SELECT NEXT VALUE FOR [{sequence}] AS [Value]");
#pragma warning restore EF1002

        // Not SingleAsync: it puts the query in a subquery, and NEXT VALUE FOR works only in a plain SELECT.
        return (await query.ToListAsync(cancellationToken)).Single();
    }
}
