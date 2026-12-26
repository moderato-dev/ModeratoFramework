namespace Moderato.Context;

/// <summary>The settable <see cref="ICurrentOrigin"/> of a DI scope (scoped).</summary>
public sealed class CurrentOriginAccessor : ICurrentOrigin
{
    /// <inheritdoc/>
    public WorkOrigin Origin { get; private set; } = WorkOrigin.None;

    /// <summary>Sets the origin; add to it with <c>Set(accessor.Origin with { UnitId = unitId })</c>.</summary>
    /// <param name="origin">The origin.</param>
    public void Set(WorkOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        Origin = origin;
    }
}
