using Banking.Application.Contracts.Transfers;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Transfers.Errors;
using Banking.Domain.Transfers;
using Moderato.Results;

namespace Banking.Application.Transfers;

public sealed class StartTransferHandler(
    IAccountRepository accounts,
    ITransferRepository transfers,
    TimeProvider time
)
{
    public async Task<Result<StartTransferResponse, StartTransferError>> HandleAsync(
        StartTransferRequest request,
        CancellationToken cancellationToken)
    {
        var amount = Amount.Create(request.Amount);
        if (amount.IsFailure)
            return (StartTransferError)amount.Error;

        foreach (var accountId in new[] { request.FromAccountId, request.ToAccountId })
        {
            if (await accounts.GetAsync(accountId, cancellationToken) is null)
                return (StartTransferError)new AccountErrors.NotFound(accountId);
        }

        var started = Transfer.Start(request.FromAccountId, request.ToAccountId, amount.Value, time);
        if (started.IsFailure)
            return (StartTransferError)started.Error;

        var saved = await transfers.SaveAsync(started.Value, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new transfer cannot conflict: its ID is new.")
            : new StartTransferResponse { TransferId = started.Value.Id };
    }
}
