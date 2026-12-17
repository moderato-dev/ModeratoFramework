using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.DiscountCodes.FindDiscountCodes;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

namespace Reservations.Infrastructure.Database.DiscountCodes;

/// <summary>Discount code lookups straight from <c>reservations.DiscountCodes</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class DiscountCodeReadStore(ReservationsDbContext db) : IDiscountCodeReadStore
{
    /// <inheritdoc />
    public async Task<PagedResult<DiscountCodeListItem>> FindAsync(FindDiscountCodesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var codes = db.DiscountCodes.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.CodeStartsWith))
        {
            var prefix = query.CodeStartsWith.Trim().ToUpperInvariant();
            codes = codes.Where(d => d.Code.StartsWith(prefix));
        }

        if (query.IsActive is { } isActive) codes = codes.Where(d => d.IsActive == isActive);
        if (query.PerformanceId is { } performanceId) codes = codes.Where(d => d.PerformanceId == performanceId);

        var total = await codes.LongCountAsync(cancellationToken);
        var items = await codes
            .OrderBy(d => d.Code).ThenBy(d => d.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(d => new DiscountCodeListItem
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
            })
            .ToListAsync(cancellationToken);
        return PagedResult.Create(items, query, total);
    }
}
