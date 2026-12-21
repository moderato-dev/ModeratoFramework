using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Contracts;
using Moderato.Testing;

namespace Banking.Domain.Tests.Accounts;

public sealed class ManagingAnAccount
{
    [Fact]
    public void An_account_is_renamed()
    {
        var account = MovingMoney.OpenAccount();
        var name = AccountName.Create("  Rainy day  ").AssertSuccess();

        account.Rename(name).AssertSuccess();

        Assert.Equal("Rainy day", account.Name.Value);
    }

    [Theory]
    [InlineData("", AccountNameProblem.Empty)]
    [InlineData("   ", AccountNameProblem.Empty)]
    [InlineData("Savings <script>", AccountNameProblem.InvalidCharacters)]
    public void An_account_name_is_required_and_plain(string name, AccountNameProblem problem) =>
        Assert.Equal(problem, AccountName.Create(name).AssertFailure().Is<AccountErrors.InvalidName>().Reason);

    [Fact]
    public void An_account_name_is_at_most_the_maximum_length() =>
        Assert.Equal(
            AccountNameProblem.TooLong,
            AccountName.Create(
                new string('a', StringLengths.Name + 1)).AssertFailure().Is<AccountErrors.InvalidName>().Reason);

    [Fact]
    public void The_withdrawal_limit_changes_within_its_bounds()
    {
        var account = MovingMoney.OpenAccount();

        account.ChangeWithdrawalLimit(WithdrawalLimit.Create(250m).AssertSuccess()).AssertSuccess();

        Assert.Equal(250m, account.WithdrawalLimit.Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10_000.01)]
    [InlineData(10.001)]
    public void A_withdrawal_limit_outside_its_bounds_is_refused(decimal limit) =>
        Assert.Equal(AccountConstants.MaxWithdrawalLimit,
            WithdrawalLimit.Create(limit).AssertFailure().Is<AccountErrors.InvalidWithdrawalLimit>().Maximum);

    [Fact]
    public void A_closed_account_cannot_be_renamed_or_changed()
    {
        var account = MovingMoney.OpenAccount();
        account.Close().AssertSuccess();

        account.Rename(AccountName.Create("Other").AssertSuccess()).AssertFailure().Is<AccountErrors.Closed>();
        account.ChangeWithdrawalLimit(WithdrawalLimit.Default).AssertFailure().Is<AccountErrors.Closed>();
    }

    [Fact]
    public void An_account_with_money_on_it_cannot_be_closed()
    {
        var account = MovingMoney.OpenAccount(balance: 12.5m);

        var error = account.Close().AssertFailure().Is<AccountErrors.NotEmpty>();

        Assert.Equal((12.5m, false), (error.Balance, account.IsClosed));
    }

    [Fact]
    public void Closing_a_closed_account_changes_nothing()
    {
        var account = MovingMoney.OpenAccount();

        account.Close().AssertSuccess();
        account.Close().AssertSuccess();

        Assert.True(account.IsClosed);
    }
}
