using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

// <snippet:rename-account-handler>
// Load, compare the version, one domain method, save.
public sealed record RenameAccountCommand(AccountId AccountId, RenameAccountRequest Request, long ExpectedVersion);

public sealed class RenameAccountHandler(
    IAccountRepository accounts,
    IAuditScopeFactory audits
) : ICommandHandler<RenameAccountCommand, Result<AccountResponse, RenameAccountError>>
{
    public async Task<Result<AccountResponse, RenameAccountError>> HandleAsync(
        RenameAccountCommand command,
        CancellationToken cancellationToken)
    {
        var name = AccountName.Create(command.Request.Name);
        if (name.IsFailure)
            return name.Failure;

        var account = await accounts.GetAsync(command.AccountId, cancellationToken);
        if (account is null)
            return new AccountErrors.NotFound(command.AccountId);

        if (account.Version != command.ExpectedVersion)
            return new StaleVersionError(command.ExpectedVersion, account.Version);

        var renamed = account.Rename(name.Value);
        if (renamed.IsFailure)
            return renamed.Failure;

        using var audit = audits.Begin("audit.accounts.renamed", ("accountName", account.Name.Value));

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return account.ToResponse();
    }
}
// </snippet:rename-account-handler>
