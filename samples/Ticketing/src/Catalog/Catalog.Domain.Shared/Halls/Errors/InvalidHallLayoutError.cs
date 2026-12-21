using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

/// <summary>The hall layout breaks a rule of its shape.</summary>
/// <param name="Problem">Which rule.</param>
/// <param name="Subject">The zone name, row label or seat label concerned; empty when none.</param>
public sealed record InvalidHallLayoutError(HallLayoutProblem Problem, string Subject) : RuleViolationError("halls.layout-invalid");
