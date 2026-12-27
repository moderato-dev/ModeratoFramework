using System.ComponentModel.DataAnnotations;
using Banking.Application.Contracts.Customers.Responses;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Customers.Queries;

// <snippet:eligible-customers-query keep-docs>
/// <summary>
/// Customers who can open an account now (not blocked, below the maximum of open accounts); HTTP <c>QUERY</c>.
/// </summary>
public sealed record EligibleCustomersQuery : PageRequest, IQuery<PagedResult<CustomerLookupItem>>
{
    /// <summary>Part of the name, case-insensitive.</summary>
    /// <example>love</example>
    [MaxLength(StringLengths.Name)]
    public string? Search { get; init; }
}
// </snippet:eligible-customers-query>
