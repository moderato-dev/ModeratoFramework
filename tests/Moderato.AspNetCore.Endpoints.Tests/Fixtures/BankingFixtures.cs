using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.Endpoints.Tests.Fixtures;

[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

// Flat constants: a nested public class (BankingPermissions.AccountsOpen) is CA1034 under AnalysisLevel latest-all.
public static class BankingPermissions
{
    public const string AccountsOpen = "accounts.open";
    public const string AccountsRead = "accounts.read";

    public static IReadOnlyList<string> All { get; } = [AccountsOpen, AccountsRead];
}

public sealed record CustomerResponse
{
    /// <example>42</example>
    public required CustomerId CustomerId { get; init; }

    /// <example>Jan Janssens</example>
    public required string Name { get; init; }
}

/// <summary>
/// A page query with non-nullable filters left at their defaults: ASP.NET Core requires them unless they are in the
/// query.
/// </summary>
public sealed record AccountsQuery : PageRequest
{
    public bool IsClosedIncluded { get; init; }

    public int MinimumBalance { get; init; }

    public SortDirection Direction { get; init; }
}

public sealed record EligibleCustomersQuery : PageRequest
{
    /// <example>jans</example>
    [MaxLength(100)]
    public string? Search { get; init; }
}

public sealed record RenameCustomerRequest
{
    /// <example>42</example>
    public required CustomerId CustomerId { get; init; }

    /// <example>Jan Janssens</example>
    public required string Name { get; init; }
}
