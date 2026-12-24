using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Transfers;
using Banking.Domain.Shared.Transfers.Errors;
using Banking.Domain.Transfers;
using Banking.Domain.Transfers.Events;
using Microsoft.Extensions.Time.Testing;
using Moderato.Testing;

namespace Banking.Domain.Tests.Transfers;

public sealed class TransferringMoney
{
    private static readonly FakeTimeProvider Time = new();
    private static readonly AccountId From = AccountId.New(Time);
    private static readonly AccountId To = AccountId.New(Time);

    [Fact]
    public void A_transfer_starts_with_the_withdrawal_and_a_deadline()
    {
        var transfer = Start();

        var events = transfer.DequeueEvents();

        Assert.Equal(TransferStatus.Withdrawing, transfer.Status);
        Assert.Equal(
            [
                new TransferStarted(transfer.Id, Time.GetUtcNow().AddHours(TransferConstants.DeadlineInHours)),
                new TransferEntryRequested(transfer.Id, From, TransferEntry.Withdrawal, transfer.Amount),
            ],
            events);
    }

    [Fact]
    public void A_transfer_needs_two_different_accounts() =>
        Transfer.Start(From, From, Euro(40m), Time).AssertFailure().Is<TransferErrors.SameAccount>();

    [Fact]
    public void Withdrawn_money_is_deposited_and_completes_the_transfer()
    {
        var transfer = InStatus(TransferStatus.Withdrawing);

        transfer.RecordEntry(TransferEntry.Withdrawal, isBooked: true);
        Assert.Equal((TransferEntry.Deposit, To), Requested(transfer));
        transfer.RecordEntry(TransferEntry.Deposit, isBooked: true);

        Assert.Equal((TransferStatus.Completed, null), (transfer.Status, Requested(transfer)));
    }

    [Fact]
    public void A_refused_withdrawal_ends_the_transfer_without_moving_money()
    {
        var transfer = InStatus(TransferStatus.Withdrawing);

        transfer.RecordEntry(TransferEntry.Withdrawal, isBooked: false);

        Assert.Equal((TransferStatus.Refused, null), (transfer.Status, Requested(transfer)));
    }

    [Theory]
    [InlineData(true, TransferStatus.Refunded)]
    [InlineData(false, TransferStatus.RefundRefused)]
    public void A_refused_deposit_is_refunded_or_left_to_an_employee(bool isBooked, TransferStatus status)
    {
        var transfer = InStatus(TransferStatus.Depositing);

        transfer.RecordEntry(TransferEntry.Deposit, isBooked: false);
        Assert.Equal((TransferEntry.Refund, From), Requested(transfer));
        transfer.RecordEntry(TransferEntry.Refund, isBooked);

        Assert.Equal(status, transfer.Status);
    }

    [Theory]
    [InlineData(TransferStatus.Depositing, TransferEntry.Withdrawal, true)]
    [InlineData(TransferStatus.Refused, TransferEntry.Withdrawal, false)]
    [InlineData(TransferStatus.Completed, TransferEntry.Deposit, true)]
    [InlineData(TransferStatus.Refunding, TransferEntry.Deposit, false)]
    [InlineData(TransferStatus.Refunded, TransferEntry.Refund, true)]
    [InlineData(TransferStatus.RefundRefused, TransferEntry.Refund, false)]
    public void An_answer_that_comes_twice_changes_nothing(TransferStatus status, TransferEntry entry, bool isBooked)
    {
        var transfer = InStatus(status);

        transfer.RecordEntry(entry, isBooked);

        Assert.Equal((status, null), (transfer.Status, Requested(transfer)));
    }

    [Fact]
    public void Money_withdrawn_after_the_deadline_is_refunded()
    {
        var transfer = InStatus(TransferStatus.Expired);

        transfer.RecordEntry(TransferEntry.Withdrawal, isBooked: true);

        Assert.Equal((TransferStatus.Refunding, (TransferEntry.Refund, From)), (transfer.Status, Requested(transfer)));
    }

    [Fact]
    public void A_withdrawal_refused_after_the_deadline_leaves_the_transfer_expired()
    {
        var transfer = InStatus(TransferStatus.Expired);

        transfer.RecordEntry(TransferEntry.Withdrawal, isBooked: false);

        Assert.Equal((TransferStatus.Expired, null), (transfer.Status, Requested(transfer)));
    }

    [Theory]
    [InlineData(TransferStatus.Depositing)]
    [InlineData(TransferStatus.Completed)]
    [InlineData(TransferStatus.Refused)]
    [InlineData(TransferStatus.Refunding)]
    [InlineData(TransferStatus.Refunded)]
    public void The_deadline_undoes_nothing_once_the_sending_account_answered(TransferStatus status)
    {
        var transfer = InStatus(status);

        var isExpired = transfer.Expire();

        Assert.Equal((false, status), (isExpired, transfer.Status));
    }

    private static Transfer Start() => Transfer.Start(From, To, Euro(40m), Time).AssertSuccess();

    private static Transfer InStatus(TransferStatus status)
    {
        var transfer = Start();
        if (status == TransferStatus.Expired)
            transfer.Expire();

        (TransferEntry Entry, bool IsBooked)[] answers = status switch
        {
            TransferStatus.Withdrawing or TransferStatus.Expired => [],
            TransferStatus.Refused => [(TransferEntry.Withdrawal, false)],
            TransferStatus.Depositing => [(TransferEntry.Withdrawal, true)],
            TransferStatus.Completed => [(TransferEntry.Withdrawal, true), (TransferEntry.Deposit, true)],
            TransferStatus.Refunding => [(TransferEntry.Withdrawal, true), (TransferEntry.Deposit, false)],
            _ => [
                (TransferEntry.Withdrawal, true),
                (TransferEntry.Deposit, false),
                (TransferEntry.Refund, status == TransferStatus.Refunded)
            ],
        };
        foreach (var (entry, isBooked) in answers)
            transfer.RecordEntry(entry, isBooked);

        Assert.Equal(status, transfer.Status);
        transfer.DequeueEvents();
        return transfer;
    }

    private static (TransferEntry Entry, AccountId AccountId)? Requested(Transfer transfer) =>
        transfer.DequeueEvents().OfType<TransferEntryRequested>().SingleOrDefault() is { } request
            ? (request.Entry, request.AccountId)
            : null;

    private static Amount Euro(decimal value) => Amount.Create(value).AssertSuccess();
}
