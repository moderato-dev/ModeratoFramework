using Banking.Domain.Shared.Transfers;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Transfers.Events;

/// <summary>An account booked or refused what a transfer asked. Consumer: Banking itself (the transfer).</summary>
/// <param name="TransferId">The transfer that asked.</param>
/// <param name="Entry">What it asked.</param>
/// <param name="IsBooked">Whether the account booked it; false when it refused.</param>
public sealed record TransferEntryAnsweredIntegrationEvent(TransferId TransferId, TransferEntry Entry, bool IsBooked)
    : IIntegrationEvent<TransferEntryAnsweredIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "banking.transfer-entry-answered.v1";
}
