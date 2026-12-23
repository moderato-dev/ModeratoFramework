using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Transfers;
using Moderato.Domain;

namespace Banking.Domain.Transfers.Events;

public sealed record TransferEntryRequested(
    TransferId TransferId,
    AccountId AccountId,
    TransferEntry Entry,
    Amount Amount
) : IDomainEvent;
