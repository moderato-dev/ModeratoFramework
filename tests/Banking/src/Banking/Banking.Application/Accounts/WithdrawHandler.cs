using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed record WithdrawCommand(AccountId AccountId, MoneyRequest Request);

public sealed class WithdrawHandler(
    IAccountRepository accounts,
    IAuditScopeFactory audits
) : ICommandHandler<WithdrawCommand, Result<BalanceResponse, WithdrawError>>
{
    public async Task<Result<BalanceResponse, WithdrawError>> HandleAsync(
        WithdrawCommand command,
        CancellationToken cancellationToken)
    {
        var amount = Amount.Create(command.Request.Amount);
        if (amount.IsFailure)
            return amount.Failure;

        var account = await accounts.GetAsync(command.AccountId, cancellationToken);
        if (account is null)
            return new AccountErrors.NotFound(command.AccountId);

        var withdrawn = account.Withdraw(amount.Value);
        if (withdrawn.IsFailure)
            return withdrawn.Failure;

        using var audit = audits.Begin("audit.accounts.withdrawn", ("amount", amount.Value.Value));

        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return account.ToBalance();
    }
}
