using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Application.Contracts.ModeratoArea.Responses;

/// <summary>A ModeratoAggregate in the list of ModeratoFeature.</summary>
public sealed record ModeratoFeatureItem
{
    /// <summary>The ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required ModeratoAggregateId Id { get; init; }

    /// <summary>The name.</summary>
    /// <example>Example</example>
    public required string Name { get; init; }
}
