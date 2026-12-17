using Moderato.Contracts;

namespace Banking.Application.Contracts.Accounts;

/// <summary>A page of a customer's accounts, oldest first; bound from the query string.</summary>
public sealed record CustomerAccountsQuery : PageRequest
{
    /// <summary>Whether closed accounts are listed too.</summary>
    /// <example>false</example>
    public bool IsClosedIncluded { get; init; }
}
