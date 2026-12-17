using System.ComponentModel.DataAnnotations;
using Banking.Domain.Shared.Customers;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Customers;

// <snippet:eligible-customers-query keep-docs>
/// <summary>Customers who can open an account now (not blocked, below the maximum of open accounts); HTTP <c>QUERY</c>.</summary>
public sealed record EligibleCustomersQuery : PageRequest
{
    /// <summary>Part of the name, case-insensitive.</summary>
    /// <example>love</example>
    [MaxLength(CustomerConstants.NameMaxLength)]
    public string? Search { get; init; }
}
// </snippet:eligible-customers-query>
