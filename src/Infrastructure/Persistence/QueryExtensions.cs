using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Common;

namespace PharmaTrace.Infrastructure.Persistence;

internal static class QueryExtensions
{
    /// <summary>The query must have an order that never changes, or a row can appear on two pages.</summary>
    public static async Task<Page<T>> ToPageAsync<T>(
        this IQueryable<T> query, IPageRequest request, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new Page<T>(items, request.Page, request.PageSize, total);
    }
}
