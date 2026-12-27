using System.ComponentModel.DataAnnotations;
using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Contracts.Transfers.Requests;

/// <summary>Moves money from one account to another.</summary>
public sealed record StartTransferRequest
{
    /// <summary>The account that pays.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required AccountId FromAccountId { get; init; }

    /// <summary>The account that receives; another one than the paying account.</summary>
    /// <example>0193a6f2-8d52-7e3f-8c21-6a4d3b2f9e58</example>
    public required AccountId ToAccountId { get; init; }

    /// <summary>The amount in euro, in whole cents.</summary>
    /// <example>40.00</example>
    [Range(AccountConstants.MinAmount, AccountConstants.MaxAmount)]
    public required decimal Amount { get; init; }
}
