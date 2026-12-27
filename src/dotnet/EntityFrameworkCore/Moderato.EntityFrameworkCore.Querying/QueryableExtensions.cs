using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

namespace Moderato.EntityFrameworkCore.Querying;

/// <summary>Read store helpers: optional filters, the order the user chose and one page with a projection.</summary>
public static class QueryableExtensions
{
    /// <summary>Filters only when <paramref name="isApplied"/> is true: an optional filter of a list request.</summary>
    /// <returns>The filtered query, or <paramref name="source"/> unchanged.</returns>
    public static IQueryable<T> WhereIf<T>(
        this IQueryable<T> source,
        bool isApplied,
        Expression<Func<T, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicate);
        return isApplied ? source.Where(predicate) : source;
    }

    /// <summary>Orders by the column the user chose, in the direction the user chose; end with a unique key
    /// (<c>ThenBy(r => r.Id)</c>), so a page is stable.</summary>
    /// <returns>The ordered query.</returns>
    public static IOrderedQueryable<T> OrderBy<T, TKey>(
        this IQueryable<T> source,
        Expression<Func<T, TKey>> keySelector,
        SortDirection direction)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(keySelector);
        return direction == SortDirection.Descending
            ? source.OrderByDescending(keySelector)
            : source.OrderBy(keySelector);
    }

    /// <summary>Counts all rows, then reads the requested page projected to <typeparamref name="TResult"/>. Ordered
    /// input, so a page is stable; a page past the last one is empty with correct metadata, without a second
    /// query.</summary>
    /// <returns>The page.</returns>
    [SuppressMessage("Moderato", "MOD0402:Page with ToPagedResultAsync", Justification = "This is ToPagedResultAsync.")]
    public static async Task<PagedResult<TResult>> ToPagedResultAsync<T, TResult>(
        this IOrderedQueryable<T> source,
        PageRequest request,
        Expression<Func<T, TResult>> projection,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(projection);

        var total = await source.LongCountAsync(cancellationToken).ConfigureAwait(false);
        var skip = (long)(request.Page - 1) * request.PageSize;
        if (skip >= total)
            return PagedResult.Create<TResult>([], request, total);

        var items = await source
            .Skip((int)skip).Take(request.PageSize)
            .Select(projection)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return PagedResult.Create(items, request, total);
    }
}
