namespace Catalog.Domain.Shared.Performances;

/// <summary>Limits of a performance, shared by the domain, the contracts and the database.</summary>
public static class PerformanceConstants
{
    /// <summary>Maximum length of a title.</summary>
    public const int TitleMaxLength = 200;

    /// <summary>Minutes a hall needs between two performances (from the end of one to the start of the next).</summary>
    public const int TurnaroundMinutes = 60;

    /// <summary>The highest price of one ticket, in euro cents (10 000 EUR).</summary>
    public const int MaxPriceInCents = 1_000_000;
}
