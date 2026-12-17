using Payments.Application.Contracts.Payments;
using Payments.Application.Payments.FindPayments;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

namespace Payments.Infrastructure.Database.Payments;

/// <summary>Payment lookups straight from <c>payments.Payments</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class PaymentReadStore(PaymentsDbContext db) : IPaymentReadStore
{
    /// <inheritdoc />
    public async Task<PagedResult<PaymentListItem>> FindAsync(FindPaymentsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var payments = db.Payments.AsNoTracking();
        if (query.State is { } state) payments = payments.Where(p => p.State == state);
        if (query.OrderId is { } orderId) payments = payments.Where(p => p.OrderId == orderId);
        if (query.CustomerId is { } customerId) payments = payments.Where(p => p.CustomerId == customerId);
        if (query.StartedFrom is { } from) payments = payments.Where(p => p.StartedAt >= from);
        if (query.StartedBefore is { } before) payments = payments.Where(p => p.StartedAt < before);

        var total = await payments.LongCountAsync(cancellationToken);
        var items = await payments
            .OrderByDescending(p => p.StartedAt).ThenBy(p => p.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(p => new PaymentListItem
            {
                PaymentId = p.Id,
                OrderId = p.OrderId,
                CustomerId = p.CustomerId,
                State = p.State,
                AmountInCents = p.AmountInCents,
                Currency = p.Currency,
                StartedAt = p.StartedAt,
            })
            .ToListAsync(cancellationToken);
        return PagedResult.Create(items, query, total);
    }
}
