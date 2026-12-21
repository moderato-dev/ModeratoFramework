using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

/// <summary>Deposits money. Idempotent by the endpoint's <c>Idempotency-Key</c>, committed with the balance.</summary>
public sealed class DepositHandler(
    IAccountRepository accounts
)
{
    /// <summary>Deposits.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="request">The amount.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The new balance, or why it failed.</returns>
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
