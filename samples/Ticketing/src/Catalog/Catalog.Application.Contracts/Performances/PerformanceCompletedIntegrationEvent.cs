using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Contracts.Performances;

/// <summary><c>catalog.performance-completed.v1</c>: a performance on sale has ended (daily job); partition key = performance ID.</summary>
/// <param name="PerformanceId">The performance.</param>
/// <param name="HallId">Its hall.</param>
/// <param name="CompletedAt">When it was marked completed, UTC.</param>
public sealed record PerformanceCompletedIntegrationEvent(PerformanceId PerformanceId, HallId HallId, DateTimeOffset CompletedAt) : IIntegrationEvent;
