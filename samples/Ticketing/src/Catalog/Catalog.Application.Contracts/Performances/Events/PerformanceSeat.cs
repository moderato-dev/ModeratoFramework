namespace Catalog.Application.Contracts.Performances.Events;

/// <summary>A seat of the performance's hall (in <see cref="PerformancePutOnSaleIntegrationEvent"/>).</summary>
/// <param name="Zone">The seat's zone: prices are per zone.</param>
/// <param name="Row">The seat's row label.</param>
/// <param name="Seat">The seat's label, unique within the hall.</param>
public sealed record PerformanceSeat(string Zone, string Row, string Seat);
