using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

namespace Moderato.EntityFrameworkCore.Querying;

/// <summary>Read store helpers: optional filters and one page with a projection.</summary>
public static class QueryableExtensions
{
    /// <summary>Filters only when <paramref name="isApplied"/> is true: an optional filter of a list request.</summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="source">The query.</param>
    /// <param name="isApplied">Whether the filter was given, e.g. <c>query.State is not null</c>.</param>
    /// <param name="predicate">The filter.</param>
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

    /// <summary>
    /// Counts all rows, then reads the requested page projected to <typeparamref name="TResult"/>. Ordered input, so a
    /// page is stable; a page past the last one is empty with correct metadata, without a second query.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <typeparam name="TResult">The item type of the page.</typeparam>
    /// <param name="source">The filtered and ordered query.</param>
    /// <param name="request">The page requested.</param>
    /// <param name="projection">The row to item mapping, translated to SQL.</param>
    /// <param name="cancellationToken">Cancels the queries.</param>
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
