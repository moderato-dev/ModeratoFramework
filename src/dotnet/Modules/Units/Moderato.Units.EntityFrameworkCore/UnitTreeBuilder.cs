namespace Moderato.Units.EntityFrameworkCore;

/// <summary>What the app chooses for the units it stores: whether an old slug keeps leading to a renamed
/// unit.</summary>
public sealed class UnitTreeBuilder
{
    internal UnitTreeBuilder()
    {
    }

    internal FormerSlugPolicy? FormerSlugs { get; private set; }

    /// <summary>After a rename the old slug keeps redirecting; no other unit below the same parent can take
    /// it.</summary>
    public UnitTreeBuilder ReserveOldSlugs() => With(new FormerSlugPolicy(IsKept: true, FreeAfter: null));

    /// <summary>After a rename the old slug redirects for <paramref name="period"/>; then another unit can take
    /// it.</summary>
    /// <param name="period">How long it is kept.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="period"/> is not positive.</exception>
    public UnitTreeBuilder FreeOldSlugsAfter(TimeSpan period)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(period, TimeSpan.Zero);
        return With(new FormerSlugPolicy(IsKept: true, period));
    }

    /// <summary>After a rename the old slug is free at once and does not redirect.</summary>
    public UnitTreeBuilder FreeOldSlugsAtOnce() => With(new FormerSlugPolicy(IsKept: false, FreeAfter: null));

    private UnitTreeBuilder With(FormerSlugPolicy policy)
    {
        FormerSlugs = policy;
        return this;
    }
}

internal sealed record FormerSlugPolicy(bool IsKept, TimeSpan? FreeAfter);
