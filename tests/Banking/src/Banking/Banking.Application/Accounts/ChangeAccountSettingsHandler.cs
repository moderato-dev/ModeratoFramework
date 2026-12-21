using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed class ChangeAccountSettingsHandler(
    IAccountRepository accounts
)
{
    public async Task<Result<(AccountPatch Model, long Version), AccountErrors.NotFound>> GetPatchModelAsync(
        AccountId accountId, CancellationToken cancellationToken) =>
        await accounts.GetAsync(accountId, cancellationToken) is { } account
            ? (
                new AccountPatch { Name = account.Name.Value, WithdrawalLimit = account.WithdrawalLimit.Value },
                account.Version)
            : new AccountErrors.NotFound(accountId);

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
