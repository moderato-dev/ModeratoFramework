using Payments.Application.Contracts.Payments;
using Payments.Application.Payments.FindPayments;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;

namespace Payments.Infrastructure.Database.Payments;

/// <summary>Payment lookups straight from <c>payments.Payments</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class PaymentReadStore(PaymentsDbContext db) : IPaymentReadStore
{
    /// <inheritdoc />
    public Task<PagedResult<PaymentListItem>> FindAsync(FindPaymentsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return db.Payments.AsNoTracking()
            .WhereIf(query.State is not null, p => p.State == query.State)
            .WhereIf(query.OrderId is not null, p => p.OrderId == query.OrderId)
            .WhereIf(query.CustomerId is not null, p => p.CustomerId == query.CustomerId)
            .WhereIf(query.StartedFrom is not null, p => p.StartedAt >= query.StartedFrom)
            .WhereIf(query.StartedBefore is not null, p => p.StartedAt < query.StartedBefore)
            .OrderByDescending(p => p.StartedAt).ThenBy(p => p.Id)
            .ToPagedResultAsync(query, p => new PaymentListItem
            {
                PaymentId = p.Id,
                OrderId = p.OrderId,
                CustomerId = p.CustomerId,
                State = p.State,
                AmountInCents = p.AmountInCents,
                Currency = p.Currency,
                StartedAt = p.StartedAt,
            }, cancellationToken);
    }
}
