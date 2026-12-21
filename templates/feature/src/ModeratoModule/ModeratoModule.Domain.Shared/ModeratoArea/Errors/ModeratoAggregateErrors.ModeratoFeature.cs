using Moderato.Results;

namespace ModeratoModule.Domain.Shared.ModeratoArea.Errors;

public static partial class ModeratoAggregateErrors
{
    public sealed record ModeratoFeatureNotAllowed() : RuleViolationError("moderato-area.moderato-feature-not-allowed");
}
