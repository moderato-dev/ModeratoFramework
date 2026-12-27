using Banking.Domain.Shared.Transfers;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Transfers.Events;

/// <summary>
/// A transfer started and must have its money by <paramref name="DueAt"/>. Consumer: Banking itself (a timeout).
/// </summary>
/// <param name="TransferId">The transfer.</param>
/// <param name="DueAt">When it expires if the sending account has not answered.</param>
public sealed record TransferStartedIntegrationEvent(TransferId TransferId, DateTimeOffset DueAt)
    : IIntegrationEvent<TransferStartedIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "banking.transfer-started.v1";
}
