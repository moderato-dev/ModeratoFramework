using System.ComponentModel.DataAnnotations;
using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Contracts.Accounts.Requests;

/// <summary>A deposit or a withdrawal.</summary>
public sealed record MoneyRequest
{
    /// <summary>The amount in euro, in whole cents.</summary>
    /// <example>50.25</example>
    [Range(AccountConstants.MinAmount, AccountConstants.MaxAmount)]
    public required decimal Amount { get; init; }
}
