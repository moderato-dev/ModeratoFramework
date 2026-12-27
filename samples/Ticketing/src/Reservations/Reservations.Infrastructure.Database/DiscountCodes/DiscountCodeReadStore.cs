using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Reservations.Application.Contracts.DiscountCodes.Queries;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Application.DiscountCodes;

namespace Reservations.Infrastructure.Database.DiscountCodes;

public sealed class DiscountCodeReadStore(
    ReservationsDbContext db
) : IDiscountCodeReadStore
{
    public Task<PagedResult<DiscountCodeListItem>> FindAsync(
        FindDiscountCodesQuery query,
        CancellationToken cancellationToken)
    {
        var prefix = query.CodeStartsWith?.Trim().ToUpperInvariant();
        return db.DiscountCodes.AsNoTracking()
            .WhereIf(!string.IsNullOrEmpty(prefix), d => d.Code.StartsWith(prefix!))
            .WhereIf(query.IsActive is not null, d => d.IsActive == query.IsActive)
            .WhereIf(query.PerformanceId is not null, d => d.PerformanceId == query.PerformanceId)
            .OrderBy(d => d.Code).ThenBy(d => d.Id)
            .ToPagedResultAsync(query, DiscountCodeMappings.ToListItem, cancellationToken);
    }
}
