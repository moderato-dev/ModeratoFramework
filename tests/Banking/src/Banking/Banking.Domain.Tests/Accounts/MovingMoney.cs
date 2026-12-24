using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Microsoft.Extensions.Time.Testing;
using Moderato.Testing;

namespace Banking.Domain.Tests.Accounts;

public sealed class MovingMoney
{
    private static readonly FakeTimeProvider Time = new();

    [Fact]
    public void A_deposit_raises_the_balance()
    {
        var account = OpenAccount();

        account.Deposit(Euro(120.50m)).AssertSuccess();
        account.Deposit(Euro(0.01m)).AssertSuccess();

        Assert.Equal(120.51m, account.Balance);
    }

    [Fact]
    public void A_withdrawal_lowers_the_balance()
    {
        var account = OpenAccount(balance: 100m);

        account.Withdraw(Euro(40m)).AssertSuccess();

        Assert.Equal(60m, account.Balance);
    }

    [Fact]
    public void A_withdrawal_larger_than_the_balance_is_insufficient_funds()
    {
        var account = OpenAccount(balance: 30m);

        var error = account.Withdraw(Euro(30.01m)).AssertFailure().Is<AccountErrors.InsufficientFunds>();

        Assert.Equal((30m, 30.01m, 30m), (error.Balance, error.Requested, account.Balance));
    }

    [Fact]
    public void A_withdrawal_above_the_withdrawal_limit_is_refused_even_with_enough_money()
    {
        var account = OpenAccount(balance: 5_000m);

        var error = account.Withdraw(
            Euro(
                AccountConstants.DefaultWithdrawalLimit + 1)).AssertFailure()
                    .Is<AccountErrors.WithdrawalLimitExceeded>();

        Assert.Equal(AccountConstants.DefaultWithdrawalLimit, error.Limit);
    }

    [Fact]
    public void A_closed_account_takes_no_deposits_or_withdrawals()
    {
        var account = OpenAccount();
        account.Close().AssertSuccess();

        account.Deposit(Euro(10m)).AssertFailure().Is<AccountErrors.Closed>();
        account.Withdraw(Euro(10m)).AssertFailure().Is<AccountErrors.Closed>();
    }

    [Theory]
    [InlineData(0, AmountProblem.NotPositive)]
    [InlineData(-5, AmountProblem.NotPositive)]
    [InlineData(1_000_000.01, AmountProblem.TooLarge)]
    [InlineData(1.005, AmountProblem.TooManyDecimals)]
    public void An_amount_is_positive_whole_cents_and_at_most_a_million(decimal value, AmountProblem problem) =>
        Assert.Equal(problem, Amount.Create(value).AssertFailure().Is<AccountErrors.InvalidAmount>().Reason);

    [Fact]
    public void The_welcome_bonus_is_paid_once()
    {
        var account = OpenAccount();

        account.PayWelcomeBonus();
        account.PayWelcomeBonus();

        Assert.Equal((AccountConstants.WelcomeBonus, true), (account.Balance, account.IsWelcomeBonusPaid));
    }

    [Fact]
    public void A_closed_account_gets_no_welcome_bonus()
    {
        var account = OpenAccount();
        account.Close().AssertSuccess();

        account.PayWelcomeBonus();

        Assert.Equal((0m, false), (account.Balance, account.IsWelcomeBonusPaid));
    }

    internal static Account OpenAccount(decimal balance = 0m)
    {
        var account = Account.Open(
            StoredCustomers.Active(),
            openAccounts: 0,
            maxAccounts: 5,
            AccountName.Create("Daily").AssertSuccess(),
            Time).AssertSuccess();
        if (balance > 0)
            account.Deposit(Euro(balance)).AssertSuccess();
        return account;
    }

    private static Amount Euro(decimal value) => Amount.Create(value).AssertSuccess();
}
