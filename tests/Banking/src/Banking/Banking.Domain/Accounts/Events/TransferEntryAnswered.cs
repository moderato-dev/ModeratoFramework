using Banking.Domain.Shared.Transfers;
using Moderato.Domain;

namespace Banking.Domain.Accounts.Events;

public sealed record TransferEntryAnswered(TransferId TransferId, TransferEntry Entry, bool IsBooked) : IDomainEvent;
