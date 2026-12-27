using System.ComponentModel.DataAnnotations;
using Banking.Domain.Shared.Accounts;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Accounts.Requests;

// <snippet:open-account-request keep-docs>
/// <summary>Opens an account for a customer.</summary>
public sealed record OpenAccountRequest
{
    /// <summary>The account's name.</summary>
    /// <example>Holiday savings</example>
    [Required, MaxLength(StringLengths.Name), RegularExpression(AccountConstants.NamePattern)]
    public required string Name { get; init; }
}
// </snippet:open-account-request>
