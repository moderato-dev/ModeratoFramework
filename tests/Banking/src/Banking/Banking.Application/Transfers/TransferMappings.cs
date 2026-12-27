using Banking.Application.Contracts.Transfers.Responses;
using Banking.Domain.Transfers;

namespace Banking.Application.Transfers;

public static class TransferMappings
{
    public static TransferResponse ToResponse(this Transfer transfer) => new()
    {
        TransferId = transfer.Id,
        FromAccountId = transfer.FromAccountId,
        ToAccountId = transfer.ToAccountId,
        Amount = transfer.Amount.Value,
        Status = transfer.Status,
        StartedAt = transfer.StartedAt,
        Version = transfer.Version,
    };
}
