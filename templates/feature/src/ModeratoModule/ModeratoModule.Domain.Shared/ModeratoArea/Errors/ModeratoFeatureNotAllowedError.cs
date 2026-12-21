using Moderato.Results;

namespace ModeratoModule.Domain.Shared.ModeratoArea.Errors;

/// <summary>ModeratoFeature is not allowed. A placeholder: replace it with the real rule errors of the ModeratoAggregate, each derived from its error kind.</summary>
public sealed record ModeratoFeatureNotAllowedError() : RuleViolationError("moderato-area.moderato-feature-not-allowed");
