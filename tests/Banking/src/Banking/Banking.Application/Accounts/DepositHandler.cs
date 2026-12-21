using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed class DepositHandler(
    IAccountRepository accounts
)
{
    public async Task<Result<BalanceResponse, DepositError>> HandleAsync(
        AccountId accountId, MoneyRequest request, CancellationToken cancellationToken)
    {
        var amount = Amount.Create(request.Amount);
        if (amount.IsFailure)
            return (DepositError)amount.Error;

        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
            return (DepositError)new AccountErrors.NotFound(accountId);

        var deposited = account.Deposit(amount.Value);
        if (deposited.IsFailure)
            return (DepositError)deposited.Error;

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return (DepositError)saved.Error;

        return account.ToBalance();
    }
}
