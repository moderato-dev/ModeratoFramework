using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Transfers;

namespace Banking.Application.Contracts.Transfers.Responses;

/// <summary>A transfer and how far it is.</summary>
public sealed record TransferResponse
{
    /// <summary>The ID.</summary>
    /// <example>0193a6f2-9e63-7f40-9d32-7b5e4c30af69</example>
    public required TransferId TransferId { get; init; }

    /// <summary>The account that pays.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required AccountId FromAccountId { get; init; }

    /// <summary>The account that receives.</summary>
    /// <example>0193a6f2-8d52-7e3f-8c21-6a4d3b2f9e58</example>
    public required AccountId ToAccountId { get; init; }

    /// <summary>The amount in euro.</summary>
    /// <example>40.00</example>
    public required decimal Amount { get; init; }

    /// <summary>How far the transfer is.</summary>
    /// <example>Completed</example>
    public required TransferStatus Status { get; init; }

    /// <summary>When it was started.</summary>
    /// <example>2026-03-02T09:00:00+00:00</example>
    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>The version: the <c>ETag</c>.</summary>
    /// <example>3</example>
    public required long Version { get; init; }
}
