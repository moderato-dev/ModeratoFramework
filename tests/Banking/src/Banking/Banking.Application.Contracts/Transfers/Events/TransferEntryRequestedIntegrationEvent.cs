using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Transfers;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Transfers.Events;

/// <summary>
/// A transfer asks an account for a booking. Consumer: Banking itself (the account), which always answers with
/// <see cref="TransferEntryAnsweredIntegrationEvent"/>.
/// </summary>
/// <param name="TransferId">The transfer: the correlation ID of the answer.</param>
/// <param name="AccountId">The account to book on.</param>
/// <param name="Entry">What to book.</param>
/// <param name="Amount">The amount in euro.</param>
public sealed record TransferEntryRequestedIntegrationEvent(
    TransferId TransferId,
    AccountId AccountId,
    TransferEntry Entry,
    decimal Amount
) : IIntegrationEvent<TransferEntryRequestedIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "banking.transfer-entry-requested.v1";
}
