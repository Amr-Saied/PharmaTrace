using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PharmaTrace.Domain.Serialization;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Serialization;

/// <summary>Sends all rows in one stream. This is much faster than one INSERT for each box.</summary>
internal static class BoxBulkInsert
{
    private const int TimeoutInSeconds = 60;

    /// <summary>Needs an open transaction, so the boxes are never saved without their batch.</summary>
    public static async Task InsertBoxesAsync(
        this PharmaTraceDbContext db, Guid productId, Guid batchId, IEnumerable<string> serials,
        CancellationToken cancellationToken)
    {
        var transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Boxes are saved only inside a transaction.");

        using var rows = new DataTable();
        rows.Columns.Add(nameof(Box.ProductId), typeof(Guid));
        rows.Columns.Add(nameof(Box.BatchId), typeof(Guid));
        rows.Columns.Add(nameof(Box.Serial), typeof(string));
        rows.Columns.Add(nameof(Box.Status), typeof(string));
        foreach (var serial in serials)
        {
            rows.Rows.Add(productId, batchId, serial, nameof(BoxStatus.SerialReserved));
        }

        // Without CheckConstraints, a bulk insert does not check the foreign keys.
        using var bulk = new SqlBulkCopy(
            (SqlConnection)db.Database.GetDbConnection(),
            SqlBulkCopyOptions.CheckConstraints,
            (SqlTransaction)transaction.GetDbTransaction())
        {
            DestinationTableName = "Boxes",
            BulkCopyTimeout = TimeoutInSeconds,
        };
        foreach (DataColumn column in rows.Columns)
        {
            bulk.ColumnMappings.Add(column.ColumnName, column.ColumnName);
        }

        await bulk.WriteToServerAsync(rows, cancellationToken);
    }
}
