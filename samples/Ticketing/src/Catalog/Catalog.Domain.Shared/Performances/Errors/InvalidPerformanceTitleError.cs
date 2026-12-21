using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The title is not valid.</summary>
/// <param name="Reason">Why.</param>
public sealed record InvalidPerformanceTitleError(PerformanceTitleProblem Reason) : InvalidError("performances.title-invalid");
