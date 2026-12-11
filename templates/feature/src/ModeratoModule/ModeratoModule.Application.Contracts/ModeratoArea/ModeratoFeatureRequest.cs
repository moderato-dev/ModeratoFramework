using System.ComponentModel.DataAnnotations;

namespace ModeratoModule.Application.Contracts.ModeratoArea;

/// <summary>ModeratoFeature: what the caller asks for (replace this summary and the property below).</summary>
public sealed record ModeratoFeatureRequest
{
    /// <summary>The name of the ModeratoAggregate.</summary>
    /// <example>Example</example>
    [Required, MaxLength(100)]
    public required string Name { get; init; }
}
