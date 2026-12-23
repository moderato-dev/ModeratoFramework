using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Transfers;
using Banking.Domain.Shared.Transfers.Errors;
using Banking.Domain.Transfers.Events;
using Moderato.Domain;
using Moderato.Results;

namespace Banking.Domain.Transfers;

// <snippet:transfer>
// process manager: an ordinary aggregate; Id is the correlation ID.
public sealed class Transfer : AggregateRoot
{
    // <snippet-hide> private constructor (EF Core binds it), properties with private setters
    private Transfer(
        TransferId id,
        AccountId fromAccountId,
        AccountId toAccountId,
        Amount amount,
        TransferStatus status,
        DateTimeOffset startedAt,
        long version)
        : base(version)
    {
        Id = id;
        FromAccountId = fromAccountId;
        ToAccountId = toAccountId;
        Amount = amount;
        Status = status;
        StartedAt = startedAt;
    }

    public TransferId Id { get; private set; }

    public AccountId FromAccountId { get; private set; }

    public AccountId ToAccountId { get; private set; }

    public Amount Amount { get; private set; }

    public TransferStatus Status { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }
    // </snippet-hide>

    public static Result<Transfer, TransferErrors.SameAccount> Start(
        AccountId from, AccountId to, Amount amount, TimeProvider time)
    {
        if (from == to)
            return new TransferErrors.SameAccount();

        var startedAt = time.GetUtcNow();
        var transfer = new Transfer(
            TransferId.New(time), from, to, amount, TransferStatus.Withdrawing, startedAt, version: 0);
        transfer.Raise(new TransferStarted(transfer.Id, startedAt.AddHours(TransferConstants.DeadlineInHours)));
        transfer.Request(TransferEntry.Withdrawal, from);
        return transfer;
    }

    public void RecordEntry(TransferEntry entry, bool isBooked)
    {
        switch (Status, entry, isBooked)
        {
            case (TransferStatus.Withdrawing, TransferEntry.Withdrawal, true):
                Status = TransferStatus.Depositing;
                Request(TransferEntry.Deposit, ToAccountId);
                break;
            case (TransferStatus.Withdrawing, TransferEntry.Withdrawal, false):
                Status = TransferStatus.Refused;
                break;
            case (TransferStatus.Depositing, TransferEntry.Deposit, true):
                Status = TransferStatus.Completed;
                break;
            case (TransferStatus.Depositing, TransferEntry.Deposit, false):
            case (TransferStatus.Expired, TransferEntry.Withdrawal, true): // late: give it back
                Status = TransferStatus.Refunding;
                Request(TransferEntry.Refund, FromAccountId);
                break;
            case (TransferStatus.Refunding, TransferEntry.Refund, _):
                Status = isBooked ? TransferStatus.Refunded : TransferStatus.RefundRefused;
                break;
            default: // a repeated answer changes nothing
                break;
        }
    }

    // Once the deposit is requested it may already be booked: the deadline no longer undoes anything.
    public bool Expire()
    {
        if (Status != TransferStatus.Withdrawing)
            return false;

        Status = TransferStatus.Expired;
        return true;
    }

    private void Request(TransferEntry entry, AccountId accountId) =>
        Raise(new TransferEntryRequested(Id, accountId, entry, Amount));
}
// </snippet:transfer>
