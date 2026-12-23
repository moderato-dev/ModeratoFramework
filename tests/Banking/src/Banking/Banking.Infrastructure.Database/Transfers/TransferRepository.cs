using Banking.Domain.Shared;
using Banking.Domain.Shared.Transfers;
using Banking.Domain.Transfers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Banking.Infrastructure.Database.Transfers;

public sealed class TransferRepository(
    BankingDbContext db,
    [FromKeyedServices(BankingNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : ITransferRepository
{
    public Task<Transfer?> GetAsync(TransferId transferId, CancellationToken cancellationToken) =>
        db.Transfers.SingleOrDefaultAsync(t => t.Id == transferId, cancellationToken);

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(
        Transfer transfer,
        CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(transfer.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(transfer, cancellationToken);
    }
}
