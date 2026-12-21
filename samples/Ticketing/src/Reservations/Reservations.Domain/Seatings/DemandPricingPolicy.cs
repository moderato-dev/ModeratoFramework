using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Seatings;

public static class DemandPricingPolicy
{
    public const decimal PeakOccupancy = 0.85m;
    public const decimal PeakOccupancyWhenSoon = 0.70m;
    public const decimal HighOccupancy = 0.60m;
    public const decimal HighOccupancyWhenSoon = 0.40m;
    public const decimal LowOccupancyBelow = 0.20m;
    public static readonly TimeSpan Soon = TimeSpan.FromHours(48);
    public static readonly TimeSpan FarOut = TimeSpan.FromDays(14);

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

    public static decimal FactorOf(PriceLevel level) => level switch
    {
        PriceLevel.Low => 0.90m,
        PriceLevel.Normal => 1.00m,
        PriceLevel.High => 1.15m,
        PriceLevel.Peak => 1.30m,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown price level."),
    };

    public static int UnitPrice(int basePriceInCents, PriceLevel level) =>
        (int)Math.Round(basePriceInCents * FactorOf(level), 0, MidpointRounding.AwayFromZero);
}
