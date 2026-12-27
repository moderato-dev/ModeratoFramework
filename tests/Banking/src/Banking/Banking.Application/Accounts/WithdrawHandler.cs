using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed class WithdrawHandler(
    IAccountRepository accounts
)
{
    public async Task<Result<BalanceResponse, WithdrawError>> HandleAsync(
        AccountId accountId, MoneyRequest request, CancellationToken cancellationToken)
    {
        var amount = Amount.Create(request.Amount);
        if (amount.IsFailure)
            return amount.Failure;

        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
            return new AccountErrors.NotFound(accountId);

        var withdrawn = account.Withdraw(amount.Value);
        if (withdrawn.IsFailure)
            return withdrawn.Failure;

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return account.ToBalance();
    }
}
