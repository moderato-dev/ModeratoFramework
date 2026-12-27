using System.Net;
using Microsoft.AspNetCore.Http;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.DiscountCodes.Requests;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Contracts.Seatings.Responses;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.IntegrationTests.Fixtures;

public static class ReservationsCalls
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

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

    public static string LowerCase(string text) => new([.. text.Select(char.ToLowerInvariant)]);

    public static string UniqueCode(string prefix) =>
        $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 9, 32)].ToUpperInvariant();
}
