using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed record ChangeAccountSettingsCommand(AccountId AccountId, AccountPatch Patched, long ReadVersion);

public sealed class ChangeAccountSettingsHandler(
    IAccountRepository accounts,
    IAuditScopeFactory audits
) : ICommandHandler<ChangeAccountSettingsCommand, Result<AccountResponse, ChangeAccountSettingsError>>
{
    public async Task<Result<AccountResponse, ChangeAccountSettingsError>> HandleAsync(
        ChangeAccountSettingsCommand command,
        CancellationToken cancellationToken)
    {
        var name = AccountName.Create(command.Patched.Name);
        if (name.IsFailure)
            return name.Failure;

        var limit = WithdrawalLimit.Create(command.Patched.WithdrawalLimit);
        if (limit.IsFailure)
            return limit.Failure;

        var account = await accounts.GetAsync(command.AccountId, cancellationToken);
        if (account is null)
            return new AccountErrors.NotFound(command.AccountId);

        if (account.Version != command.ReadVersion)
            return new ConcurrencyConflictError();

        var renamed = account.Rename(name.Value);
        if (renamed.IsFailure)
            return renamed.Failure;

        var changed = account.ChangeWithdrawalLimit(limit.Value);
        if (changed.IsFailure)
            return changed.Failure;

        using var audit = audits.Begin("audit.accounts.settings-changed");

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return account.ToResponse();
    }
}
