using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>The performance does not end after it starts (400 on <c>EndsAt</c>).</summary>
public sealed record InvalidPerformanceTimesError() : DomainError("performances.times-invalid");
