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
            return (WithdrawError)amount.Error;

        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
            return (WithdrawError)new AccountErrors.NotFound(accountId);

        var withdrawn = account.Withdraw(amount.Value);
        if (withdrawn.IsFailure)
            return (WithdrawError)withdrawn.Error;   // widening operator on the union

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return (WithdrawError)saved.Error;

        return account.ToBalance();
    }
}
