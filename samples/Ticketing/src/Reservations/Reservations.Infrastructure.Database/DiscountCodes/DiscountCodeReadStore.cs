using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.DiscountCodes.FindDiscountCodes;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;

namespace Reservations.Infrastructure.Database.DiscountCodes;

/// <summary>Discount code lookups straight from <c>reservations.DiscountCodes</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class DiscountCodeReadStore(ReservationsDbContext db) : IDiscountCodeReadStore
{
    /// <inheritdoc />
    public Task<PagedResult<DiscountCodeListItem>> FindAsync(FindDiscountCodesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var prefix = query.CodeStartsWith?.Trim().ToUpperInvariant();
        return db.DiscountCodes.AsNoTracking()
            .WhereIf(!string.IsNullOrEmpty(prefix), d => d.Code.StartsWith(prefix!))
            .WhereIf(query.IsActive is not null, d => d.IsActive == query.IsActive)
            .WhereIf(query.PerformanceId is not null, d => d.PerformanceId == query.PerformanceId)
            .OrderBy(d => d.Code).ThenBy(d => d.Id)
            .ToPagedResultAsync(query, d => new DiscountCodeListItem
            {
                DiscountCodeId = d.Id,
                Code = d.Code,
                Percentage = d.Percentage,
                ValidFrom = d.ValidFrom,
                ValidUntil = d.ValidUntil,
                MaxRedemptions = d.MaxRedemptions,
                Redemptions = d.RedemptionCount,
                PerformanceId = d.PerformanceId,
                IsActive = d.IsActive,
            }, cancellationToken);
    }
}
