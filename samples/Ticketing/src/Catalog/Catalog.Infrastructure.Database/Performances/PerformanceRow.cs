using System.Text.Json;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;

namespace Catalog.Infrastructure.Database.Performances;

/// <summary>Storage row of a performance (<c>catalog.Performances</c>); the price list is a JSON document.</summary>
internal sealed class PerformanceRow
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public PerformanceId Id { get; set; }

    public HallId HallId { get; set; }

    public string Title { get; set; } = string.Empty;

    public DateTimeOffset StartsAt { get; set; }

    public DateTimeOffset EndsAt { get; set; }

    public PerformanceState State { get; set; }

    public string Prices { get; set; } = "[]";

    public long Version { get; set; }

    public Performance ToDomain() => Performance.FromStorage(
        Id, HallId, PerformanceTitle.FromStorage(Title), PerformanceTimes.FromStorage(StartsAt, EndsAt),
        PriceList.FromStorage([.. (JsonSerializer.Deserialize<List<StoredPrice>>(Prices, Options) ?? [])
            .Select(price => new Price(price.Zone, price.TicketType, price.AmountInCents))]),
        State, Version);

    public void ApplyFrom(Performance performance)
    {
        HallId = performance.HallId;
        Title = performance.Title.Value;
        StartsAt = performance.Times.Start;
        EndsAt = performance.Times.End;
        State = performance.State;
        Prices = JsonSerializer.Serialize(
            performance.PriceList.Prices.Select(price => new StoredPrice(price.ZoneName, price.TicketType, price.AmountInCents)).ToList(), Options);
    }

    /// <summary>The stored JSON shape of a price (ticket type by name).</summary>
    private sealed record StoredPrice(string Zone, TicketType TicketType, int AmountInCents);
}
