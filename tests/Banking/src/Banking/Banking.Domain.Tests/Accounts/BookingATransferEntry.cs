using Banking.Domain.Accounts;
using Banking.Domain.Accounts.Events;
using Banking.Domain.Shared.Transfers;
using Microsoft.Extensions.Time.Testing;
using Moderato.Testing;

namespace Banking.Domain.Tests.Accounts;

public sealed class BookingATransferEntry
{
    private static readonly TransferId Transfer = TransferId.New(new FakeTimeProvider());

    [Theory]
    [InlineData(TransferEntry.Withdrawal, 60)]
    [InlineData(TransferEntry.Deposit, 140)]
    [InlineData(TransferEntry.Refund, 140)]
    public void An_entry_moves_the_balance_and_is_answered(TransferEntry entry, decimal balance)
    {
        var account = MovingMoney.OpenAccount(balance: 100m);

        account.BookTransferEntry(Transfer, entry, Euro(40m));

        Assert.Equal((balance, new TransferEntryAnswered(Transfer, entry, true)), (account.Balance, Answer(account)));
    }

    [Fact]
    public void A_refused_entry_is_answered_too()
    {
        var account = MovingMoney.OpenAccount(balance: 30m);

        account.BookTransferEntry(Transfer, TransferEntry.Withdrawal, Euro(40m));

        Assert.Equal(
            (30m, new TransferEntryAnswered(Transfer, TransferEntry.Withdrawal, false)),
            (account.Balance, Answer(account)));
    }

    private static TransferEntryAnswered Answer(Account account) =>
        Assert.Single(account.DequeueEvents().OfType<TransferEntryAnswered>());

    private static Amount Euro(decimal value) => Amount.Create(value).AssertSuccess();
}
