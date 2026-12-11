using System.ComponentModel.DataAnnotations;
using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Contracts.Accounts;

/// <summary>Opens an account for a customer.</summary>
public sealed record OpenAccountRequest
{
    /// <summary>The account's name.</summary>
    /// <example>Holiday savings</example>
    [Required, MaxLength(AccountConstants.NameMaxLength), RegularExpression(AccountConstants.NamePattern)]
    public required string Name { get; init; }
}
