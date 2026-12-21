using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Seatings;

/// <summary>
/// Demand pricing: the price level of a performance from its occupancy (sold + held share) and the time until it
/// starts, and the unit price = base price × factor, rounded to whole cents half away from zero (1999 × 1.15 = 2298.85
/// → 2299; 1005 × 0.90 =
/// 904.5 → 905). Peak: ≥ 85 % occupied, or ≥ 70 % within 48 hours. High: ≥ 60 %, or ≥ 40 % within 48 hours. Low: under
/// 20 % and more than 14 days out. Normal otherwise.
/// </summary>
public static class DemandPricingPolicy
{
    /// <summary>Peak from this occupancy.</summary>
    public const decimal PeakOccupancy = 0.85m;

    /// <summary>Peak from this occupancy when the performance starts soon.</summary>
    public const decimal PeakOccupancyWhenSoon = 0.70m;

    /// <summary>High from this occupancy.</summary>
    public const decimal HighOccupancy = 0.60m;

    /// <summary>High from this occupancy when the performance starts soon.</summary>
    public const decimal HighOccupancyWhenSoon = 0.40m;

    /// <summary>Low below this occupancy, when far out.</summary>
    public const decimal LowOccupancyBelow = 0.20m;

    /// <summary>"Soon": the performance starts within this time.</summary>
    public static readonly TimeSpan Soon = TimeSpan.FromHours(48);

    /// <summary>"Far out": the performance starts later than this.</summary>
    public static readonly TimeSpan FarOut = TimeSpan.FromDays(14);

    /// <summary>The level for an occupancy and the time until the start.</summary>
    /// <param name="occupancy">Sold + held seats / all seats, 0–1.</param>
    /// <param name="untilStart">Time until the performance starts.</param>
    /// <returns>The level.</returns>
    public static PriceLevel LevelFor(decimal occupancy, TimeSpan untilStart)
    {
        var isSoon = untilStart <= Soon;
        if (occupancy >= PeakOccupancy || (isSoon && occupancy >= PeakOccupancyWhenSoon))
            return PriceLevel.Peak;

        if (occupancy >= HighOccupancy || (isSoon && occupancy >= HighOccupancyWhenSoon))
            return PriceLevel.High;

        if (occupancy < LowOccupancyBelow && untilStart > FarOut)
            return PriceLevel.Low;

        return PriceLevel.Normal;
    }

    /// <summary>The factor of a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>Low 0.90, Normal 1.00, High 1.15, Peak 1.30.</returns>
    public static decimal FactorOf(PriceLevel level) => level switch
    {
        PriceLevel.Low => 0.90m,
        PriceLevel.Normal => 1.00m,
        PriceLevel.High => 1.15m,
        PriceLevel.Peak => 1.30m,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown price level."),
    };

    /// <summary>The unit price at a level: base × factor, rounded to whole cents half away from zero.</summary>
    /// <param name="basePriceInCents">Catalog's price.</param>
    /// <param name="level">The level.</param>
    /// <returns>The price in cents.</returns>
    public static int UnitPrice(int basePriceInCents, PriceLevel level) =>
        (int)Math.Round(basePriceInCents * FactorOf(level), 0, MidpointRounding.AwayFromZero);
}
