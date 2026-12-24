using Banking.Domain.Accounts;
using Banking.Domain.Accounts.Events;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Customers.Errors;
using Microsoft.Extensions.Time.Testing;
using Moderato.Testing;

namespace Banking.Domain.Tests.Accounts;

// <snippet:opening-an-account-domain>
public sealed class OpeningAnAccount
{
    private const int Maximum = 3;
    private static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero));
    private static readonly AccountName Savings = AccountName.Create("Holiday savings").AssertSuccess();

    // <snippet-hide> A_customer_opens_an_empty_account_with_the_default_withdrawal_limit
    [Fact]
    public void A_customer_opens_an_empty_account_with_the_default_withdrawal_limit()
    {
        var account = Account.Open(StoredCustomers.Active(), openAccounts: 0, Maximum, Savings, Time).AssertSuccess();

        Assert.Equal(
            (StoredCustomers.Id, Savings, 0m, AccountConstants.DefaultWithdrawalLimit, false, Time.GetUtcNow()),
            (
                account.CustomerId,
                account.Name,
                account.Balance,
                account.WithdrawalLimit.Value,
                account.IsClosed,
                account.OpenedAt));
        Assert.Equal(0, account.Version);
    }
    // </snippet-hide>

    [Fact]
    public void Opening_raises_AccountOpened_marking_the_first_account()
    {
        var first = Account.Open(StoredCustomers.Active(), openAccounts: 0, Maximum, Savings, Time).AssertSuccess();
        var second = Account.Open(StoredCustomers.Active(), openAccounts: 1, Maximum, Savings, Time).AssertSuccess();

        var opened = first.AssertRaised<AccountOpened>();
        Assert.Equal(
            (first.Id, StoredCustomers.Id, Savings, Time.GetUtcNow(), true),
            (opened.AccountId, opened.CustomerId, opened.Name, opened.OpenedAt, opened.IsFirstAccount));
        Assert.False(second.AssertRaised<AccountOpened>().IsFirstAccount);
    }

    [Fact]
    public void A_blocked_customer_cannot_open_an_account()
    {
        var customer = StoredCustomers.Active();
        customer.Block();

        var error = Account.Open(customer, openAccounts: 0, Maximum, Savings, Time)
            .AssertFailure().Is<CustomerErrors.Blocked>();

        Assert.Equal(StoredCustomers.Id, error.CustomerId);
    }

    // <snippet-hide> the maximum of open accounts, time-ordered IDs
    [Fact]
    public void A_customer_with_the_maximum_of_open_accounts_cannot_open_another()
    {
        var error = Account.Open(StoredCustomers.Active(), openAccounts: Maximum, Maximum, Savings, Time)
            .AssertFailure().Is<AccountErrors.MaxReached>();

        Assert.Equal(
            (Maximum + 1, Maximum),
            (error.Actual, error.Maximum));
    }

    [Fact]
    public void Every_account_gets_a_new_ID_in_SQL_Server_order()
    {
        var first = Account.Open(StoredCustomers.Active(), 0, Maximum, Savings, Time).AssertSuccess();
        Time.Advance(TimeSpan.FromMilliseconds(1));
        var second = Account.Open(StoredCustomers.Active(), 1, Maximum, Savings, Time).AssertSuccess();

        Assert.True(
            new System.Data.SqlTypes.SqlGuid(first.Id.Value).CompareTo(
                new System.Data.SqlTypes.SqlGuid(second.Id.Value)) < 0);
    }
    // </snippet-hide>
}
// </snippet:opening-an-account-domain>
