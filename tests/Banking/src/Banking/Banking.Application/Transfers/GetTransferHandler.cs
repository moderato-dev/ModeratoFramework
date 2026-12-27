using Banking.Application.Contracts.Transfers.Responses;
using Banking.Domain.Shared.Transfers;
using Banking.Domain.Shared.Transfers.Errors;
using Banking.Domain.Transfers;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Transfers;

public sealed record GetTransferQuery(
    TransferId TransferId
) : IQuery<Result<TransferResponse, TransferErrors.NotFound>>;

public sealed class GetTransferHandler(
    ITransferRepository transfers
) : IQueryHandler<GetTransferQuery, Result<TransferResponse, TransferErrors.NotFound>>
{
    public async Task<Result<TransferResponse, TransferErrors.NotFound>> HandleAsync(
        GetTransferQuery query,
        CancellationToken cancellationToken) =>
        await transfers.GetAsync(query.TransferId, cancellationToken) is { } transfer
            ? transfer.ToResponse()
            : new TransferErrors.NotFound(query.TransferId);
}
