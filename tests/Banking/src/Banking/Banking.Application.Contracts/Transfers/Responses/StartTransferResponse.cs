using Banking.Domain.Shared.Transfers;

namespace Banking.Application.Contracts.Transfers.Responses;

/// <summary>The started transfer; its <c>Location</c> tells how far it is.</summary>
public sealed record StartTransferResponse
{
    /// <summary>The new transfer's ID.</summary>
    /// <example>0193a6f2-9e63-7f40-9d32-7b5e4c30af69</example>
    public required TransferId TransferId { get; init; }
}
