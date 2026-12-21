using Moderato.Results;

namespace ModeratoModule.Domain.Shared.ModeratoArea.Errors;

/// <summary>The errors of a ModeratoAggregate: a nested sealed record per error, derived from its error kind.</summary>
public static partial class ModeratoAggregateErrors
{
    /// <summary>
    /// ModeratoFeature is not allowed. A placeholder: replace it with the real rule errors in
    /// ModeratoAggregateErrors.cs and delete this file.
    /// </summary>
    public sealed record ModeratoFeatureNotAllowed() : RuleViolationError("moderato-area.moderato-feature-not-allowed");
}
