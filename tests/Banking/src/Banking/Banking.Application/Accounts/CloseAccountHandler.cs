using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed class CloseAccountHandler(
    IAccountRepository accounts
)
{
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
