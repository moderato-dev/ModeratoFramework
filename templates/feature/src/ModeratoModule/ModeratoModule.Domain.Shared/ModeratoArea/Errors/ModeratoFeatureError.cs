namespace ModeratoModule.Domain.Shared.ModeratoArea.Errors;

/// <summary>
/// Why ModeratoFeature fails (the use case's errors). Add each rule error as a case, translate it in locales/*.json and
/// map it in the endpoint: the switch there is exhaustive, so an unmapped error is a build error.
/// </summary>
public union ModeratoFeatureError(ModeratoAggregateErrors.ModeratoFeatureNotAllowed);
