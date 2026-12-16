using Moderato.Ids;

namespace Catalog.Domain.Shared.Halls;

/// <summary>A hall's ID: a Guid v7, known before the insert (the <c>Location</c> of the create and an idempotent replay need it).</summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId]
public readonly partial record struct HallId(Guid Value)
{
    /// <summary>A new, time-ordered ID.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>The ID.</returns>
    public static HallId New(TimeProvider time) => new(Guid.CreateVersion7((time ?? throw new ArgumentNullException(nameof(time))).GetUtcNow()));
}
