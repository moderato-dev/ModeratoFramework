using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Contracts.Performances.Queries;

/// <summary>A page of performances (HTTP <c>QUERY</c>), by start (then ID); every filter is optional.</summary>
public sealed record FindPerformancesQuery : PageRequest, IQuery<PagedResult<PerformanceListItem>>
{
    /// <summary>Only this hall.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public HallId? HallId { get; init; }

    /// <summary>Only this state.</summary>
    /// <example>OnSale</example>
    public PerformanceState? State { get; init; }

    /// <summary>Only performances starting at or after this time.</summary>
    /// <example>2026-12-01T00:00:00+00:00</example>
    public DateTimeOffset? StartsFrom { get; init; }

    /// <summary>Only performances starting before this time.</summary>
    /// <example>2027-01-01T00:00:00+00:00</example>
    public DateTimeOffset? StartsBefore { get; init; }
}
