using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

/// <summary>Renames an account the client last read at <c>expectedVersion</c> (<c>If-Match</c>).</summary>
public sealed class RenameAccountHandler(
    IAccountRepository accounts
)
{
    /// <summary>Renames the account.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="request">The request.</param>
    /// <param name="expectedVersion">The version from <c>If-Match</c>.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The renamed account, or why it failed: a stale <paramref name="expectedVersion"/> is 412, a save
    /// conflict 409.</returns>
    public async Task<Result<AccountResponse, RenameAccountError>> HandleAsync(
        AccountId accountId, RenameAccountRequest request, long expectedVersion, CancellationToken cancellationToken)
    {
        var name = AccountName.Create(request.Name);
        if (name.IsFailure)
            return (RenameAccountError)name.Error;

        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
            return (RenameAccountError)new AccountErrors.NotFound(accountId);

        if (account.Version != expectedVersion)
            return (RenameAccountError)new StaleVersionError(expectedVersion, account.Version);

        var renamed = account.Rename(name.Value);
        if (renamed.IsFailure)
            return (RenameAccountError)renamed.Error;

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return (RenameAccountError)saved.Error;

        return account.ToResponse();
    }
}
