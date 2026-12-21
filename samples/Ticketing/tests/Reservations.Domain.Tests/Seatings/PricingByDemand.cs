using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Tests.Seatings;

/// <summary>
/// The demand pricing table. Occupancy = sold + held seats / all seats. Peak: ≥ 85 %, or ≥ 70 % within 48 h. High: ≥ 60
/// %, or ≥ 40 % within 48 h. Low: under 20 % and more than 14 days out. Normal otherwise. Factor: Low 0.90, Normal
/// 1.00, High 1.15, Peak 1.30; unit price rounded to whole cents, half away from zero.
/// </summary>
public sealed class PricingByDemand
{
    [Theory]
    [InlineData(85, 30 * 24, PriceLevel.Peak)]
    [InlineData(84, 30 * 24, PriceLevel.High)]
    [InlineData(70, 48, PriceLevel.Peak)]
    [InlineData(70, 49, PriceLevel.High)]
    [InlineData(69, 24, PriceLevel.High)]
    [InlineData(60, 30 * 24, PriceLevel.High)]
    [InlineData(59, 30 * 24, PriceLevel.Normal)]
    [InlineData(40, 48, PriceLevel.High)]
    [InlineData(39, 48, PriceLevel.Normal)]
    [InlineData(40, 72, PriceLevel.Normal)]
    [InlineData(19, 14 * 24 + 1, PriceLevel.Low)]
    [InlineData(19, 14 * 24, PriceLevel.Normal)]
    [InlineData(20, 30 * 24, PriceLevel.Normal)]
    [InlineData(0, 24, PriceLevel.Normal)]
    public void The_level_follows_occupancy_and_time_until_the_start(
        int occupancyPercent,
        int hoursUntilStart,
        PriceLevel expected) =>
        Assert.Equal(
            expected,
            DemandPricingPolicy.LevelFor(occupancyPercent / 100m, TimeSpan.FromHours(hoursUntilStart)));

    [Theory]
    [InlineData(PriceLevel.Low, 2500, 2250)]
    [InlineData(PriceLevel.Normal, 2500, 2500)]
    [InlineData(PriceLevel.High, 2500, 2875)]
    [InlineData(PriceLevel.Peak, 2500, 3250)]
    public void The_unit_price_is_the_base_price_times_the_factor_of_the_level(
        PriceLevel level,
        int basePrice,
        int expected) =>
        Assert.Equal(expected, DemandPricingPolicy.UnitPrice(basePrice, level));

    [Theory]
    [InlineData(PriceLevel.High, 1999, 2299)]   // 2298.85
    [InlineData(PriceLevel.Low, 1005, 905)]     // 904.5: half away from zero
    [InlineData(PriceLevel.Low, 1999, 1799)]    // 1799.1
    [InlineData(PriceLevel.Peak, 1, 1)]         // 1.3
    public void The_unit_price_is_rounded_to_whole_cents_half_away_from_zero(
        PriceLevel level,
        int basePrice,
        int expected) =>
        Assert.Equal(expected, DemandPricingPolicy.UnitPrice(basePrice, level));
}
