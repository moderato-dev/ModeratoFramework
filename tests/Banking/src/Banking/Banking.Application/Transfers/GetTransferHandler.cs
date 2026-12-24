using Banking.Application.Contracts.Transfers;
using Banking.Domain.Shared.Transfers;
using Banking.Domain.Shared.Transfers.Errors;
using Banking.Domain.Transfers;
using Moderato.Results;

namespace Banking.Application.Transfers;

public sealed class GetTransferHandler(
    ITransferRepository transfers
)
{
    public async Task<Result<TransferResponse, TransferErrors.NotFound>> HandleAsync(
        TransferId transferId,
        CancellationToken cancellationToken) =>
        await transfers.GetAsync(transferId, cancellationToken) is { } transfer
            ? transfer.ToResponse()
            : new TransferErrors.NotFound(transferId);
}
