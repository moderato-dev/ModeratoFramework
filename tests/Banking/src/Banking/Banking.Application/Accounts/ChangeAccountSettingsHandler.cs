using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

/// <summary>
/// <c>PATCH</c>: reads the current settings as an <see cref="AccountPatch"/>, then applies the patched copy. The
/// patched values are checked by the domain again (422); the version read with the patch model guards the save (409).
/// </summary>
public sealed class ChangeAccountSettingsHandler(
    IAccountRepository accounts
)
{
    /// <summary>The current settings and the version they were read at.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The patch model and version, or <see cref="AccountErrors.NotFound"/>.</returns>
    public async Task<Result<(AccountPatch Model, long Version), AccountErrors.NotFound>> GetPatchModelAsync(
        AccountId accountId, CancellationToken cancellationToken) =>
        await accounts.GetAsync(accountId, cancellationToken) is { } account
            ? (
                new AccountPatch { Name = account.Name.Value, WithdrawalLimit = account.WithdrawalLimit.Value },
                account.Version)
            : new AccountErrors.NotFound(accountId);

    /// <summary>Applies the patched settings.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="patched">The patched copy of the patch model.</param>
    /// <param name="readVersion">The version the patch model was read at.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The changed account, or why it failed.</returns>
    public async Task<Result<AccountResponse, ChangeAccountSettingsError>> HandleAsync(
        AccountId accountId, AccountPatch patched, long readVersion, CancellationToken cancellationToken)
    {
        var name = AccountName.Create(patched.Name);
        if (name.IsFailure)
            return (ChangeAccountSettingsError)name.Error;

        var limit = WithdrawalLimit.Create(patched.WithdrawalLimit);
        if (limit.IsFailure)
            return (ChangeAccountSettingsError)limit.Error;

        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
            return (ChangeAccountSettingsError)new AccountErrors.NotFound(accountId);

        if (account.Version != readVersion)
            return (ChangeAccountSettingsError)new ConcurrencyConflictError();

        var renamed = account.Rename(name.Value);
        if (renamed.IsFailure)
            return (ChangeAccountSettingsError)renamed.Error;

        var changed = account.ChangeWithdrawalLimit(limit.Value);
        if (changed.IsFailure)
            return (ChangeAccountSettingsError)changed.Error;

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return (ChangeAccountSettingsError)saved.Error;

        return account.ToResponse();
    }
}
