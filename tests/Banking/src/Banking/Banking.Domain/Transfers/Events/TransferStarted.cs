using Banking.Domain.Shared.Transfers;
using Moderato.Domain;

namespace Banking.Domain.Transfers.Events;

public sealed record TransferStarted(TransferId TransferId, DateTimeOffset DueAt) : IDomainEvent;
