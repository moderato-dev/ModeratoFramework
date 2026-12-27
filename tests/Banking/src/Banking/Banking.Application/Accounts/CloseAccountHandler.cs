using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed record CloseAccountCommand(AccountId AccountId);

public sealed class CloseAccountHandler(
    IAccountRepository accounts,
    IAuditScopeFactory audits
) : ICommandHandler<CloseAccountCommand, Result<AccountResponse, CloseAccountError>>
{
    public async Task<Result<AccountResponse, CloseAccountError>> HandleAsync(
        CloseAccountCommand command,
        CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(command.AccountId, cancellationToken);
        if (account is null)
            return new AccountErrors.NotFound(command.AccountId);

        var closed = account.Close();
        if (closed.IsFailure)
            return closed.Failure;

        using var audit = audits.Begin("audit.accounts.closed");

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return account.ToResponse();
    }
}
