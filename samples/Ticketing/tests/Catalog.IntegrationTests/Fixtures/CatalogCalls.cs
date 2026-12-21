using System.Net;
using System.Net.Http.Headers;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Microsoft.AspNetCore.Http;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Fixtures;

/// <summary>The calls tests build on: each sends what a client would and asserts it succeeded.</summary>
public static class CatalogCalls
{
    private static readonly string[] SmallHallZones = ["Stalls", "Balcony"];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>
    /// Two zones, eight seats: Stalls (rows A and B, three seats each) and Balcony (row C, two seats).
    /// </summary>
    public static IReadOnlyList<ZoneLayout> SmallHall() =>
    [
        new() {
            Name = "Stalls",
            Rows = [
                new() { Label = "A", Seats = ["A1", "A2", "A3"] },
                new() { Label = "B", Seats = ["B1", "B2", "B3"] }
            ]
        },
        new() { Name = "Balcony", Rows = [new() { Label = "C", Seats = ["C1", "C2"] }] },
    ];

    /// <summary>One zone of <paramref name="seats"/> seats in rows of 20.</summary>
    public static IReadOnlyList<ZoneLayout> HallOf(int seats) =>
    [
        new()
        {
            Name = "Stalls",
            Rows = [.. Enumerable.Range(0, (seats + 19) / 20).Select(row => new RowLayout
            {
                Label = $"R{row + 1}",
                Seats = [.. Enumerable.Range(1, Math.Min(20, seats - (row * 20))).Select(seat => $"R{row + 1}-{seat}")],
            })],
        },
    ];

    /// <summary>A price for every zone of <see cref="SmallHall"/> and every ticket type.</summary>
    public static IReadOnlyList<TicketPrice> CompletePrices() =>
        [.. from zone in SmallHallZones
            from type in Enum.GetValues<TicketType>()
            select new TicketPrice { Zone = zone, TicketType = type, PriceInCents = zone == "Stalls" ? 2500 : 1800 }];

    public static async Task<HttpResponseMessage> SendAsync(
        this HttpClient client,
        HttpMethod method,
        string route,
        object? body = null,
        Action<HttpRequestMessage>? configure = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(route, UriKind.Relative))
        {
            Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: CatalogJson.Options),
        };
        configure?.Invoke(request);
        return await client.SendAsync(request, Cancellation);
    }

    public static Task<HttpResponseMessage> PostWithKeyAsync(
        this HttpClient client,
        string route,
        object body,
        string? key = null) =>
        client.SendAsync(
            HttpMethod.Post,
            route,
            body,
            request => request.WithIdempotencyKey(key ?? Guid.NewGuid().ToString()));

    public static Task<HttpResponseMessage> QueryAsync(this HttpClient client, string route, object query) =>
        client.SendAsync(new HttpMethod(HttpMethods.Query), route, query);

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(
            CatalogJson.Options,
            Cancellation) ?? throw new InvalidOperationException("Empty body.");

    public static async Task<HallId> CreateHallAsync(
        this HttpClient client,
        string? name = null,
        IReadOnlyList<ZoneLayout>? zones = null)
    {
        using var response = await client.PostWithKeyAsync("/api/catalog/halls",
            new CreateHallRequest { Name = name ?? $"Hall {Guid.NewGuid():N}", Zones = zones ?? SmallHall() });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return (await response.ReadAsync<CreateHallResponse>()).HallId;
    }

    public static async Task<PerformanceId> ScheduleAsync(
        this HttpClient client,
        HallId hallId,
        DateTimeOffset startsAt,
        TimeSpan? duration = null,
        string title = "Swan Lake")
    {
        using var response = await client.PostWithKeyAsync("/api/catalog/performances", new SchedulePerformanceRequest
        {
            HallId = hallId,
            Title = title,
            StartsAt = startsAt,
            EndsAt = startsAt + (duration ?? TimeSpan.FromHours(2)),
        });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return (await response.ReadAsync<SchedulePerformanceResponse>()).PerformanceId;
    }

    public static async Task<PerformanceResponse> GetPerformanceAsync(
        this HttpClient client,
        PerformanceId performanceId)
    {
        using var response = await client.SendAsync(HttpMethod.Get, $"/api/catalog/performances/{performanceId}");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadAsync<PerformanceResponse>();
    }

    public static async Task<HallResponse> GetHallAsync(this HttpClient client, HallId hallId)
    {
        using var response = await client.SendAsync(HttpMethod.Get, $"/api/catalog/halls/{hallId}");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadAsync<HallResponse>();
    }

    public static Task<HttpResponseMessage> SetPricesAsync(
        this HttpClient client, PerformanceId performanceId, long version, IReadOnlyList<TicketPrice> prices) =>
        client.SendAsync(
            HttpMethod.Put,
            $"/api/catalog/performances/{performanceId}/price-list",
            new SetPriceListRequest { Prices = prices },
            request => request.WithIfMatch(new EntityTagHeaderValue($"\"{version}\"")));

    /// <summary>
    /// A draft in a new small hall with a complete price list, starting <paramref name="startsIn"/> from now.
    /// </summary>
    public static async Task<(HallId HallId, PerformanceId PerformanceId)> ReadyToSellAsync(
        this HttpClient client, DateTimeOffset now, TimeSpan? startsIn = null)
    {
        var hallId = await client.CreateHallAsync();
        var performanceId = await client.ScheduleAsync(hallId, now + (startsIn ?? TimeSpan.FromDays(7)));
        var draft = await client.GetPerformanceAsync(performanceId);
        using var priced = await client.SetPricesAsync(performanceId, draft.Version, CompletePrices());
        await priced.AssertStatusAsync(HttpStatusCode.OK);
        return (hallId, performanceId);
    }

    public static async Task PutOnSaleAsync(this HttpClient client, PerformanceId performanceId)
    {
        using var response = await client.SendAsync(
            HttpMethod.Post,
            $"/api/catalog/performances/{performanceId}/put-on-sale");
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }
}
