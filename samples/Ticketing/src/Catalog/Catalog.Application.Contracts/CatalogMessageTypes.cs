namespace Catalog.Application.Contracts;

/// <summary>The wire names of the integration events Catalog publishes: <c>catalog.&lt;kebab&gt;.v&lt;n&gt;</c>. Subscribe by these constants.</summary>
public static class CatalogMessageTypes
{
    /// <summary><see cref="Performances.PerformancePutOnSaleIntegrationEvent"/>.</summary>
    public const string PerformancePutOnSale = "catalog.performance-put-on-sale.v1";

    /// <summary><see cref="Performances.PerformanceCancelledIntegrationEvent"/>.</summary>
    public const string PerformanceCancelled = "catalog.performance-cancelled.v1";

    /// <summary><see cref="Performances.PerformanceCompletedIntegrationEvent"/>.</summary>
    public const string PerformanceCompleted = "catalog.performance-completed.v1";
}
