using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Application.Contracts.ModeratoArea.Responses;

//#if (isGet)
/// <summary>A ModeratoAggregate, as ModeratoFeature reads it.</summary>
//#else
/// <summary>The result of ModeratoFeature.</summary>
//#endif
public sealed record ModeratoFeatureResponse
{
    /// <summary>The ID of the ModeratoAggregate.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required ModeratoAggregateId Id { get; init; }
//#if (isGet)

    /// <summary>The name.</summary>
    /// <example>Example</example>
    public required string Name { get; init; }

    /// <summary>The version: the <c>ETag</c>, and the <c>If-Match</c> of a change.</summary>
    /// <example>3</example>
    public required long Version { get; init; }
//#endif
}
