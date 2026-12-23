using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Moderato.Contracts;

/// <summary>
/// One page of a list plus the metadata to navigate it. A page out of range is an empty list with correct metadata.
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
public sealed record PagedResult<T>
{
    /// <summary>
    /// Creates a page; prefer <see cref="PagedResult.Create{T}(IReadOnlyList{T}, int, int, long)"/>. Public so the page
    /// can be deserialized.
    /// </summary>
    /// <param name="items">The items on the page.</param>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The maximum number of items per page.</param>
    /// <param name="totalItems">The number of items over all pages.</param>
    public PagedResult(IReadOnlyList<T> items, int page, int pageSize, long totalItems)
    {
        Items = items;
        Page = page;
        PageSize = pageSize;
        TotalItems = totalItems;
        TotalPages = pageSize > 0 ? (int)((totalItems + pageSize - 1) / pageSize) : 0;
    }

    /// <summary>The items on this page.</summary>
    /// <example>[]</example>
    public IReadOnlyList<T> Items { get; }

    /// <summary>The 1-based page number.</summary>
    /// <example>1</example>
    public int Page { get; }

    /// <summary>The maximum number of items per page.</summary>
    /// <example>25</example>
    public int PageSize { get; }

    /// <summary>The number of items over all pages.</summary>
    /// <example>42</example>
    public long TotalItems { get; }

    /// <summary>The number of pages, 0 when there are no items.</summary>
    /// <example>2</example>
    // [Required] documents it as always present; the document generator accepts that only on a property JSON can set.
    [Required, JsonInclude]
    public int TotalPages { get; private init; }
}

/// <summary>Factory for <see cref="PagedResult{T}"/>; lets the compiler infer the item type.</summary>
public static class PagedResult
{
    /// <summary>Creates a page and computes <see cref="PagedResult{T}.TotalPages"/>.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The items on the page; empty when the page is out of range.</param>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The maximum number of items per page.</param>
    /// <param name="totalItems">The number of items over all pages.</param>
    /// <returns>The page.</returns>
    public static PagedResult<T> Create<T>(IReadOnlyList<T> items, int page, int pageSize, long totalItems)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new PagedResult<T>(items, page, pageSize, totalItems);
    }

    /// <summary>Creates a page for a request.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The items on the page; empty when the page is out of range.</param>
    /// <param name="request">The request that was answered.</param>
    /// <param name="totalItems">The number of items over all pages.</param>
    /// <returns>The page.</returns>
    public static PagedResult<T> Create<T>(IReadOnlyList<T> items, PageRequest request, long totalItems)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Create(items, request.Page, request.PageSize, totalItems);
    }
}
