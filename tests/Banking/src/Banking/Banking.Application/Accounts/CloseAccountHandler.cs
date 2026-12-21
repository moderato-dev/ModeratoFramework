using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

/// <summary>Closes an empty account.</summary>
public sealed class CloseAccountHandler(
    IAccountRepository accounts
)
{
    /// <summary>Closes the account.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The closed account, or why it failed.</returns>
    public async Task<Result<AccountResponse, CloseAccountError>> HandleAsync(
        AccountId accountId,
        CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
            return (CloseAccountError)new AccountErrors.NotFound(accountId);

        var closed = account.Close();
        if (closed.IsFailure)
            return (CloseAccountError)closed.Error;

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return (CloseAccountError)saved.Error;

        return account.ToResponse();
    }
}
