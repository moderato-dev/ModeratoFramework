using Moderato.Contracts;

namespace Banking.Application.Contracts.Accounts.Queries;

// <snippet:customer-accounts-query keep-docs>
/// <summary>A page of a customer's accounts, oldest first by default; bound from the query string.</summary>
public sealed record CustomerAccountsQuery : PageRequest
{
    /// <summary>Whether closed accounts are listed too.</summary>
    /// <example>false</example>
    public bool IsClosedIncluded { get; init; }

    /// <summary>The column to sort on.</summary>
    /// <example>Balance</example>
    public AccountSort Sort { get; init; }

    /// <summary>The order of that column.</summary>
    /// <example>Descending</example>
    public SortDirection Direction { get; init; }
}
// </snippet:customer-accounts-query>
