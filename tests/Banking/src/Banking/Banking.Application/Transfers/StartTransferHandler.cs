using Banking.Application.Contracts.Transfers.Requests;
using Banking.Application.Contracts.Transfers.Responses;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Transfers.Errors;
using Banking.Domain.Transfers;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Transfers;

public sealed class StartTransferHandler(
    IAccountRepository accounts,
    ITransferRepository transfers,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<StartTransferRequest, Result<StartTransferResponse, StartTransferError>>
{
    public async Task<Result<StartTransferResponse, StartTransferError>> HandleAsync(
        StartTransferRequest command,
        CancellationToken cancellationToken)
    {
        var amount = Amount.Create(command.Amount);
        if (amount.IsFailure)
            return amount.Failure;

        foreach (var accountId in new[] { command.FromAccountId, command.ToAccountId })
        {
            if (await accounts.GetAsync(accountId, cancellationToken) is null)
                return new AccountErrors.NotFound(accountId);
        }

        var started = Transfer.Start(command.FromAccountId, command.ToAccountId, amount.Value, time);
        if (started.IsFailure)
            return started.Failure;

        using var audit = audits.Begin("audit.transfers.started", ("amount", amount.Value.Value));

        var saved = await transfers.SaveAsync(started.Value, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new transfer cannot conflict: its ID is new.")
            : new StartTransferResponse { TransferId = started.Value.Id };
    }
}
