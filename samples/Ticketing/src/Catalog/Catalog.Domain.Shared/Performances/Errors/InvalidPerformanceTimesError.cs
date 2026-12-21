using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The performance does not end after it starts.</summary>
public sealed record InvalidPerformanceTimesError() : InvalidError("performances.times-invalid");
