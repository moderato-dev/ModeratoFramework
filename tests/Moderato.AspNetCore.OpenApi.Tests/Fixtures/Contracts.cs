using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.AspNetCore.OpenApi.Tests.Fixtures;

/// <summary>Opens an account for a customer.</summary>
public sealed record OpenAccountRequest
{
    /// <summary>The name the customer gives
    /// the account.</summary>
    /// <example>Holiday savings</example>
    [Required, MaxLength(50), RegularExpression("^[A-Za-z ]+$")]
    public required string Name { get; init; }

    /// <summary>The branch that manages the account.</summary>
    /// <example>12</example>
    public BranchNumber? Branch { get; init; }

    /// <summary>The customer's own reference, if any.</summary>
    /// <example>null</example>
    [MaxLength(30)]
    public string? Reference { get; init; }
}

public sealed record OpenAccountResponse
{
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required AccountId AccountId { get; init; }

    /// <example>42</example>
    public required CustomerId CustomerId { get; init; }

    /// <summary>The receipt number as invariant text.</summary>
    /// <example>17</example>
    public required string ReceiptNumber { get; init; }
}

public sealed record EligibleCustomersQuery : PageRequest
{
    /// <summary>
    /// Part of the customer
    /// name.
    /// </summary>
    /// <example>jans</example>
    [MaxLength(100)]
    public string? Search { get; init; }

    /// <summary>The order of the names.</summary>
    /// <example>Descending</example>
    public SortDirection Direction { get; init; }
}

/// <summary>
/// A customer who can open an
/// account.
/// <para>Paged by the query.</para>
/// </summary>
public sealed record CustomerLookupItem
{
    /// <example>42</example>
    public required CustomerId CustomerId { get; init; }

    /// <example>Jan Janssens</example>
    public required string Name { get; init; }
}

public sealed record TicketResponse
{
    /// <example>TCK-0042</example>
    public required TicketCode Code { get; init; }

    // No <example> on purpose: the convention test must find it.
    public string? Note { get; init; }

    /// <example>2.5</example>
    public TicketFee? Fee { get; init; }

    // Lists and maps of a component: the component's own properties carry the examples.
    public IReadOnlyList<CustomerLookupItem> Watchers { get; init; } = [];

    public IReadOnlyDictionary<string, CustomerLookupItem> WatchersByRole { get; init; } =
        new Dictionary<string, CustomerLookupItem>();
}
