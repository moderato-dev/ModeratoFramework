using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Contracts.Performances;
using Microsoft.AspNetCore.Http;
using Moderato.Contracts;
using Moderato.Testing.Integration;
using Payments.Application.Contracts.Payments;
using Payments.Infrastructure.FakePsp;
using Payments.IntegrationTests.Fixtures;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Contracts.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using CatalogPerformanceId = Catalog.Domain.Shared.Performances.PerformanceId;
using CatalogTicketType = Catalog.Domain.Shared.Performances.TicketType;

namespace Ticketing.FlowTests.Fixtures;

/// <summary>What the actors do over HTTP: the programmer, the buyer, the back office, and the PSP's webhook.</summary>
public static class TicketingCalls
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
            Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: TicketingJson.Options),
        };
        configure?.Invoke(request);
        return await client.SendAsync(request, Cancellation);
    }

    public static Task<HttpResponseMessage> PostWithKeyAsync(this HttpClient client, string route, object body) =>
        client.SendAsync(
            HttpMethod.Post,
            route,
            body,
            request => request.WithIdempotencyKey(Guid.NewGuid().ToString()));

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(
            TicketingJson.Options,
            Cancellation) ?? throw new InvalidOperationException("Empty body.");

    /// <summary>
    /// The programmer's part: a hall (zone "Stalls", seats S1…Sn), a performance next week priced Adult 2500 (other
    /// types 1500), put on sale; settled until Reservations sells it.
    /// </summary>
    public static async Task<PerformanceId> OnSaleAsync(
        this TicketingApi api,
        int seats = 8,
        string tenant = TicketingApi.Acme)
    {
        using var programmer = api.Programmer(tenant);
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
        var startsAt = api.Time.GetUtcNow().AddDays(7);
        using var scheduled = await programmer.PostWithKeyAsync("/api/catalog/"
            + "performances", new SchedulePerformanceRequest
        {
            HallId = (await hall.ReadAsync<CreateHallResponse>()).HallId,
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
            Prices = [
                .. Enum.GetValues<CatalogTicketType>().Select(
                    type => new TicketPrice {
                        Zone = "Stalls",
                        TicketType = type,
                        PriceInCents = type == CatalogTicketType.Adult ? 2500 : 1500
                    })
            ],
        }, request => request.WithIfMatch(new EntityTagHeaderValue($"\"{version}\"")));
        await priced.AssertStatusAsync(HttpStatusCode.OK);
        using var onSale = await programmer.SendAsync(
            HttpMethod.Post,
            $"/api/catalog/performances/{performanceId}/put-on-sale");
        await onSale.AssertStatusAsync(HttpStatusCode.NoContent);
        var reservationsId = new PerformanceId(performanceId.Value);
        using var buyer = api.Customer("programmer-check", tenant);
        await api.SettleAsync(async () =>
        {
            using var seatMap = await buyer.SendAsync(
                HttpMethod.Get,
                $"/api/reservations/performances/{reservationsId}/seat-map");
            return seatMap.StatusCode == HttpStatusCode.OK;
        }, Cancellation);
        return reservationsId;
    }

    /// <summary>The programmer cancels the performance.</summary>
    public static async Task CancelPerformanceAsync(
        this TicketingApi api,
        PerformanceId performanceId,
        string tenant = TicketingApi.Acme)
    {
        using var programmer = api.Programmer(tenant);
        using var response = await programmer.SendAsync(
            HttpMethod.Post,
            $"/api/catalog/performances/{new CatalogPerformanceId(performanceId.Value)}/cancel");
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    /// <summary>A discount code of <paramref name="percentage"/> % for the performance, valid now.</summary>
    public static async Task<string> DiscountCodeAsync(
        this TicketingApi api,
        PerformanceId performanceId,
        int percentage = 20)
    {
        using var office = api.BackOffice();
        var code = $"FLOW-{Guid.NewGuid():N}"[..14].ToUpperInvariant();
        var now = api.Time.GetUtcNow();
        using var created = await office.PostWithKeyAsync("/api/reservations/"
            + "discount-codes", new CreateDiscountCodeRequest
        {
            Code = code,
            Percentage = percentage,
            ValidFrom = now.AddDays(-1),
            ValidUntil = now.AddDays(30),
            MaxRedemptions = 10,
            PerformanceId = performanceId,
        });
        await created.AssertStatusAsync(HttpStatusCode.Created);
        return code;
    }

    /// <summary>How often the code was redeemed (paid orders).</summary>
    public static async Task<int> RedemptionsAsync(this TicketingApi api, string code)
    {
        using var office = api.BackOffice();
        using var response = await office.SendAsync(
            new HttpMethod(HttpMethods.Query),
            "/api/reservations/discount-codes",
            new FindDiscountCodesQuery { CodeStartsWith = code });
        return Assert.Single((await response.ReadAsync<PagedResult<DiscountCodeListItem>>()).Items).Redemptions;
    }

    /// <summary>The buyer holds adult seats.</summary>
    public static async Task<OrderId> HoldAsync(
        this HttpClient buyer,
        PerformanceId performanceId,
        params string[] seats)
    {
        using var response = await buyer.PostWithKeyAsync("/api/reservations/orders", new PlaceOrderRequest
        {
            PerformanceId = performanceId,
            Seats = [.. seats.Select(seat => new SeatSelection { Seat = seat, TicketType = TicketType.Adult })],
        });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return (await response.ReadAsync<PlaceOrderResponse>()).OrderId;
    }

    public static async Task ApplyCodeAsync(this HttpClient buyer, OrderId orderId, string code)
    {
        using var response = await buyer.SendAsync(
            HttpMethod.Post,
            $"/api/reservations/orders/{orderId}/discount-code",
            new ApplyDiscountCodeRequest { Code = code });
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    /// <summary>The buyer checks out, then the flow settles until Payments has the PSP page ready for them.</summary>
    public static async Task<PaymentResponse> CheckOutAsync(this TicketingApi api, HttpClient buyer, OrderId orderId)
    {
        using var response = await buyer.SendAsync(HttpMethod.Post, $"/api/reservations/orders/{orderId}/checkout",
            new RequestCheckoutRequest { BuyerEmail = "ada@example.com", BuyerName = "Ada Lovelace" });
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
        PaymentResponse? payment = null;
        await api.SettleAsync(
            async () => (payment = await buyer.FindPaymentAsync(orderId))?.RedirectUrl is not null,
            Cancellation);
        return payment!;
    }

    public static async Task<OrderResponse> OrderAsync(this HttpClient client, OrderId orderId)
    {
        using var response = await client.SendAsync(HttpMethod.Get, $"/api/reservations/orders/{orderId}");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadAsync<OrderResponse>();
    }

    public static async Task<SeatState> SeatAsync(this HttpClient client, PerformanceId performanceId, string seat)
    {
        using var response = await client.SendAsync(
            HttpMethod.Get,
            $"/api/reservations/performances/{performanceId}/seat-map");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.ReadAsync<SeatMapResponse>()).Seats.Single(s => s.Seat == seat).State;
    }

    /// <summary>
    /// The order's payment as its buyer (or the back office) sees it, or <see langword="null"/> before it exists.
    /// </summary>
    public static async Task<PaymentResponse?> FindPaymentAsync(this HttpClient client, OrderId orderId)
    {
        using var response = await client.SendAsync(HttpMethod.Get, $"/api/payments/orders/{orderId}/payment");
        return response.StatusCode == HttpStatusCode.NotFound ? null : await response.ReadAsync<PaymentResponse>();
    }

    /// <summary>
    /// The PSP posts its signed notification about the payment's session (as the FakePsp does after "Pay" or
    /// "Decline").
    /// </summary>
    public static async Task<HttpResponseMessage> PspNotifiesAsync(
        this TicketingApi api,
        PaymentResponse payment,
        string type = "session.paid",
        string? eventId = null,
        string tenant = TicketingApi.Acme)
    {
        var notification = FakePspServer.Notification(
            TicketingApi.WebhookSecret,
            payment.PaymentId.Value,
            tenant,
            api.Time.GetUtcNow(),
            type,
            eventId,
            type == "session.declined" ? "card-declined" : null);
        using var client = api.CreateAnonymousClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri("/api/payments/webhooks/fake-psp", UriKind.Relative))
        {
            Content = new StringContent(notification.Body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation(FakePspWebhookSignature.Header, notification.Signature);
        var response = await client.SendAsync(request, Cancellation);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return response;
    }
}
