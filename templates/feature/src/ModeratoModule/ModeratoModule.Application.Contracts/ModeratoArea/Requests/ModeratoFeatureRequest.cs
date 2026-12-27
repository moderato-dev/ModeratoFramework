using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace ModeratoModule.Application.Contracts.ModeratoArea.Requests;

/// <summary>ModeratoFeature: what the caller asks for (replace this summary and the property below).</summary>
public sealed record ModeratoFeatureRequest
{
    /// <summary>The name of the ModeratoAggregate.</summary>
    /// <example>Example</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string Name { get; init; }
}
