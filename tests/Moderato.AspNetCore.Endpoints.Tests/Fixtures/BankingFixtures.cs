using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.Ids;

namespace Moderato.AspNetCore.Endpoints.Tests.Fixtures;

[Id]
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
