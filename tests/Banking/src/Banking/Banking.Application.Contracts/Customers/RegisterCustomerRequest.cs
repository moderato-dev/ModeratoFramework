using System.ComponentModel.DataAnnotations;
using Banking.Domain.Shared.Customers;

namespace Banking.Application.Contracts.Customers;

/// <summary>Registers a customer.</summary>
public sealed record RegisterCustomerRequest
{
    /// <summary>The customer's full name.</summary>
    /// <example>Ada Lovelace</example>
    [Required, MaxLength(CustomerConstants.NameMaxLength), RegularExpression(CustomerConstants.NamePattern)]
    public required string Name { get; init; }

    /// <summary>The identity provider's user ID of the customer's own online banking login, if the customer has one.</summary>
    /// <example>3f1c9a52-8e0b-4c7d-9a61-2b5e7d0c4f18</example>
    [MaxLength(CustomerConstants.OnlineBankingUserIdMaxLength)]
    public string? OnlineBankingUserId { get; init; }
}
