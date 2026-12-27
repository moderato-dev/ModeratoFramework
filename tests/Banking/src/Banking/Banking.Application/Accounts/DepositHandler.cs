using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed record DepositCommand(AccountId AccountId, MoneyRequest Request);

public sealed class DepositHandler(
    IAccountRepository accounts,
    IAuditScopeFactory audits
) : ICommandHandler<DepositCommand, Result<BalanceResponse, DepositError>>
{
    public async Task<Result<BalanceResponse, DepositError>> HandleAsync(
        DepositCommand command,
        CancellationToken cancellationToken)
    {
        var amount = Amount.Create(command.Request.Amount);
        if (amount.IsFailure)
            return amount.Failure;

        var account = await accounts.GetAsync(command.AccountId, cancellationToken);
        if (account is null)
            return new AccountErrors.NotFound(command.AccountId);

        var deposited = account.Deposit(amount.Value);
        if (deposited.IsFailure)
            return deposited.Failure;

        using var audit = audits.Begin("audit.accounts.deposited", ("amount", amount.Value.Value));

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return account.ToBalance();
    }
}
