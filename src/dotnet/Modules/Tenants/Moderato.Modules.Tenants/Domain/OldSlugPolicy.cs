namespace Moderato.Modules.Tenants.Domain;

internal sealed record OldSlugPolicy
{
    public static readonly OldSlugPolicy Reserved = new();

    public static readonly OldSlugPolicy Open = new() { IsKept = false };

    public bool IsKept { get; private init; } = true;

    public TimeSpan? FreeAfter { get; private init; }

    public static OldSlugPolicy FreeAfterPeriod(TimeSpan period) => new() { FreeAfter = period };
}
