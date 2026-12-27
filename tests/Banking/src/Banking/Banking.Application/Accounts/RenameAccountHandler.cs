using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

// <snippet:rename-account-handler>
// Load, compare the version, one domain method, save.
public sealed class RenameAccountHandler(
    IAccountRepository accounts
)
{
    public async Task<Result<AccountResponse, RenameAccountError>> HandleAsync(
        AccountId accountId, RenameAccountRequest request, long expectedVersion, CancellationToken cancellationToken)
    {
        var name = AccountName.Create(request.Name);
        if (name.IsFailure)
            return name.Failure;

        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
            return new AccountErrors.NotFound(accountId);

        if (account.Version != expectedVersion)
            return new StaleVersionError(expectedVersion, account.Version);

        var renamed = account.Rename(name.Value);
        if (renamed.IsFailure)
            return renamed.Failure;

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return account.ToResponse();
    }
}
// </snippet:rename-account-handler>
