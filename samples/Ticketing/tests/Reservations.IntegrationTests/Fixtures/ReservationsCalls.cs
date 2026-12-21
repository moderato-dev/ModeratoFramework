using System.Net;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Contracts.Performances;
using Microsoft.AspNetCore.Http;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Contracts.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using CatalogPerformanceId = Catalog.Domain.Shared.Performances.PerformanceId;
using CatalogTicketType = Catalog.Domain.Shared.Performances.TicketType;

namespace Reservations.IntegrationTests.Fixtures;

/// <summary>The calls tests build on: each sends what a client would and asserts it succeeded.</summary>
public static class ReservationsCalls
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<HttpResponseMessage> SendAsync(
        this HttpClient client,
        HttpMethod method,
        string route,
        object? body = null,
        Action<HttpRequestMessage>? configure = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(route, UriKind.Relative))
        {
            Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: ReservationsJson.Options),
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
            ReservationsJson.Options,
            Cancellation) ?? throw new InvalidOperationException("Empty body.");

    /// <summary>
    /// Through Catalog: a new hall (one zone "Stalls", <paramref name="seats"/> seats S1…Sn in row S), a performance
    /// starting <paramref name="startsIn"/> from now with Adult 2500 / Child 1200 / Senior 1800 / Student 1500, put on
    /// sale, and the relay run: Reservations opened its seating.
    /// </summary>
    public static async Task<PerformanceId> OnSaleAsync(
        this ReservationsApi api,
        int seats = 8,
        TimeSpan? startsIn = null,
        string tenant = ReservationsApi.Acme)
    {
        using var programmer = api.Programmer(tenant);
        var performanceId = await programmer.ReadyToSellAsync(
            api.Time.GetUtcNow() + (startsIn ?? TimeSpan.FromDays(7)),
            seats);
        using var onSale = await programmer.SendAsync(
            HttpMethod.Post,
            $"/api/catalog/performances/{performanceId}/put-on-sale");
        await onSale.AssertStatusAsync(HttpStatusCode.NoContent);
        await api.RelayAsync(Cancellation);
        return new PerformanceId(performanceId.Value);
    }

    /// <summary>Through Catalog: a performance priced but still a draft (Reservations has no seating for it).</summary>
    public static async Task<PerformanceId> DraftAsync(this ReservationsApi api, string tenant = ReservationsApi.Acme)
    {
        using var programmer = api.Programmer(tenant);
        return new PerformanceId(
            (await programmer.ReadyToSellAsync(api.Time.GetUtcNow() + TimeSpan.FromDays(7), 8)).Value);
    }

    private static async Task<CatalogPerformanceId> ReadyToSellAsync(
        this HttpClient programmer,
        DateTimeOffset startsAt,
        int seats)
    {
        using var hall = await programmer.PostWithKeyAsync("/api/catalog/halls", new CreateHallRequest
        {
            Name = $"Hall {Guid.NewGuid():N}",
            Zones = [
                new() {
                    Name = "Stalls",
                    Rows = [new() { Label = "S", Seats = [.. Enumerable.Range(1, seats).Select(seat => $"S{seat}")] }]
                }
            ],
        });
        await hall.AssertStatusAsync(HttpStatusCode.Created);
        var hallId = (await hall.ReadAsync<CreateHallResponse>()).HallId;
        using var scheduled = await programmer.PostWithKeyAsync("/api/catalog/"
            + "performances", new SchedulePerformanceRequest
        {
            HallId = hallId,
            Title = "Swan Lake",
            StartsAt = startsAt,
            EndsAt = startsAt.AddHours(2),
        });
        await scheduled.AssertStatusAsync(HttpStatusCode.Created);
        var performanceId = (await scheduled.ReadAsync<SchedulePerformanceResponse>()).PerformanceId;
        using var draft = await programmer.SendAsync(HttpMethod.Get, $"/api/catalog/performances/{performanceId}");
        var version = (await draft.ReadAsync<PerformanceResponse>()).Version;
        using var priced = await programmer.SendAsync(HttpMethod.Put, $"/api/catalog/performances/{performanceId}/"
            + "price-list", new SetPriceListRequest
        {
            Prices =
            [
                new() { Zone = "Stalls", TicketType = CatalogTicketType.Adult, PriceInCents = 2500 },
                new() { Zone = "Stalls", TicketType = CatalogTicketType.Child, PriceInCents = 1200 },
                new() { Zone = "Stalls", TicketType = CatalogTicketType.Senior, PriceInCents = 1800 },
                new() { Zone = "Stalls", TicketType = CatalogTicketType.Student, PriceInCents = 1500 },
            ],
        }, request => request.WithIfMatch(new System.Net.Http.Headers.EntityTagHeaderValue($"\"{version}\"")));
        await priced.AssertStatusAsync(HttpStatusCode.OK);
        return performanceId;
    }

    /// <summary>Catalog cancels the performance.</summary>
    public static async Task CancelPerformanceAsync(
        this ReservationsApi api,
        PerformanceId performanceId,
        string tenant = ReservationsApi.Acme)
    {
        using var programmer = api.Programmer(tenant);
        using var response = await programmer.SendAsync(
            HttpMethod.Post,
            $"/api/catalog/performances/{performanceId}/cancel");
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    public static PlaceOrderRequest Seats(PerformanceId performanceId, params string[] seats) => new()
    {
        PerformanceId = performanceId,
        Seats = [.. seats.Select(seat => new SeatSelection { Seat = seat, TicketType = TicketType.Adult })],
    };

    public static Task<HttpResponseMessage> HoldAsync(
        this HttpClient customer,
        PerformanceId performanceId,
        params string[] seats) =>
        customer.PostWithKeyAsync("/api/reservations/orders", Seats(performanceId, seats));

    /// <summary>Holds <paramref name="seats"/> (adult tickets) and returns the new order.</summary>
    public static async Task<PlaceOrderResponse> PlaceAsync(
        this HttpClient customer,
        PerformanceId performanceId,
        params string[] seats)
    {
        using var response = await customer.HoldAsync(performanceId, seats);
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return await response.ReadAsync<PlaceOrderResponse>();
    }

    public static async Task<OrderResponse> GetOrderAsync(this HttpClient client, OrderId orderId)
    {
        using var response = await client.SendAsync(HttpMethod.Get, $"/api/reservations/orders/{orderId}");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadAsync<OrderResponse>();
    }

    public static async Task<SeatMapResponse> GetSeatMapAsync(this HttpClient client, PerformanceId performanceId)
    {
        using var response = await client.SendAsync(
            HttpMethod.Get,
            $"/api/reservations/performances/{performanceId}/seat-map");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadAsync<SeatMapResponse>();
    }

    public static SeatState StateOf(this SeatMapResponse seatMap, string seat) =>
        seatMap.Seats.Single(s => s.Seat == seat).State;

    public static Task<HttpResponseMessage> CheckoutAsync(this HttpClient client, OrderId orderId) =>
        client.SendAsync(HttpMethod.Post, $"/api/reservations/orders/{orderId}/checkout",
            new RequestCheckoutRequest { BuyerEmail = "ada@example.com", BuyerName = "Ada Lovelace" });

    public static async Task CheckedOutAsync(this HttpClient client, OrderId orderId)
    {
        using var response = await client.CheckoutAsync(orderId);
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    /// <summary>Creates a discount code (valid from yesterday for 30 days) and returns it.</summary>
    public static async Task<CreateDiscountCodeResponse> CreateCodeAsync(
        this ReservationsApi api,
        string code,
        int percentage = 20,
        int maxRedemptions = 100,
        PerformanceId? performanceId = null,
        string tenant = ReservationsApi.Acme)
    {
        using var marketing = api.Marketing(tenant);
        var now = api.Time.GetUtcNow();
        using var response = await marketing.PostWithKeyAsync("/api/reservations/"
            + "discount-codes", new CreateDiscountCodeRequest
        {
            Code = code,
            Percentage = percentage,
            ValidFrom = now.AddDays(-1),
            ValidUntil = now.AddDays(30),
            MaxRedemptions = maxRedemptions,
            PerformanceId = performanceId,
        });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return await response.ReadAsync<CreateDiscountCodeResponse>();
    }

    public static Task<HttpResponseMessage> ApplyCodeAsync(this HttpClient client, OrderId orderId, string code) =>
        client.SendAsync(
            HttpMethod.Post,
            $"/api/reservations/orders/{orderId}/discount-code",
            new ApplyDiscountCodeRequest { Code = code });

    /// <summary>The text in lower case, as a customer might type it.</summary>
    public static string LowerCase(string text) => new([.. text.Select(char.ToLowerInvariant)]);

    /// <summary>A code unique within the test class's database.</summary>
    public static string UniqueCode(string prefix) =>
        $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 9, 32)].ToUpperInvariant();
}
