using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>The title is not valid (400 on <c>Title</c>).</summary>
/// <param name="Reason">Why.</param>
public sealed record InvalidPerformanceTitleError(PerformanceTitleProblem Reason) : DomainError("performances.title-invalid");
