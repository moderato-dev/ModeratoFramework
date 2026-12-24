using Banking.Domain.Shared.Transfers;
using Moderato.Results;

namespace Banking.Domain.Transfers;

public interface ITransferRepository
{
    Task<Transfer?> GetAsync(TransferId transferId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Transfer transfer, CancellationToken cancellationToken);
}
