using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Application.Contracts.ModeratoArea;

/// <summary>The result of ModeratoFeature.</summary>
public sealed record ModeratoFeatureResponse
{
    /// <summary>The ID of the ModeratoAggregate.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required ModeratoAggregateId Id { get; init; }
}
