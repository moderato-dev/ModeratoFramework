using Moderato.Ids;

namespace Catalog.Domain.Shared.Performances;

/// <summary>A performance's ID: a Guid v7, known before the insert (the <c>Location</c> of the create, an idempotent replay and the events need it).</summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId]
public readonly partial record struct PerformanceId(Guid Value)
{
    /// <summary>A new, time-ordered ID.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>The ID.</returns>
    public static PerformanceId New(TimeProvider time) => new(Guid.CreateVersion7((time ?? throw new ArgumentNullException(nameof(time))).GetUtcNow()));
}
