using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Payments.Domain.Payments;
using Payments.Domain.Shared;
using Payments.Domain.Shared.Payments;
using Payments.Infrastructure.FakePsp;
using Reservations.Application.Contracts.Orders;
using PerformanceId = Reservations.Domain.Shared.Seatings.PerformanceId;
using ReservationsOrderId = Reservations.Domain.Shared.Orders.OrderId;
using ReservationsOrderState = Reservations.Domain.Shared.Orders.OrderState;

namespace Payments.IntegrationTests.Fixtures;

/// <summary>
/// The calls tests build on: messages as a transport delivers them, the webhook as the PSP posts it, HTTP as a client
/// sends it.
/// </summary>
public static class PaymentsCalls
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
            Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: PaymentsJson.Options),
        };
        configure?.Invoke(request);
        return await client.SendAsync(request, Cancellation);
    }

    public static Task<HttpResponseMessage> QueryAsync(this HttpClient client, string route, object query) =>
        client.SendAsync(new HttpMethod(HttpMethods.Query), route, query);

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(
            PaymentsJson.Options,
            Cancellation) ?? throw new InvalidOperationException("Empty body.");

    /// <summary>
    /// Delivers <paramref name="integrationEvent"/> to Payments' subscription of <paramref name="type"/>, as the
    /// transport would (inbox, tenant scope).
    /// </summary>
    public static Task<DeliveryResult> DeliverAsync<TEvent>(
        this PaymentsApi api,
        string type,
        TEvent integrationEvent,
        string partitionKey,
        string tenant = PaymentsApi.Acme,
        Guid? messageId = null,
        int deliveryCount = 1)
    {
        var envelope = new MessageEnvelope
        {
            MessageId = messageId ?? Guid.CreateVersion7(),
            Type = type,
            Source = type.Split('.')[0],
            OccurredAt = api.Time.GetUtcNow(),
            Body = JsonSerializer.SerializeToUtf8Bytes(integrationEvent, PaymentsJson.Options),
            Headers = new Dictionary<string, string> { ["tenant-id"] = tenant },
            PartitionKey = partitionKey,
        };
        return api.Factory.Services.GetRequiredService<IMessagePump>().DeliverAsync(
            $"{PaymentsNames.Module}.{type}",
            envelope,
            deliveryCount,
            Cancellation);
    }

    /// <summary>
    /// An order awaiting payment in Reservations (scripted) and its checkout delivered to Payments, then the relay run:
    /// the payment is pending with its session open at the PSP.
    /// </summary>
    public static async Task<Payment> CheckedOutAsync(
        this PaymentsApi api,
        int amountInCents = 5000,
        string customerId = "customer-1",
        string tenant = PaymentsApi.Acme)
    {
        var orderId = new ReservationsOrderId(Guid.CreateVersion7());
        var expiresAt = api.Time.GetUtcNow().AddMinutes(15);
        api.Orders.Add(
            new PayableOrder(
                orderId,
                amountInCents,
                "EUR",
                ReservationsOrderState.AwaitingPayment,
                expiresAt,
                customerId));
        var delivered = await api.DeliverAsync(
            OrderCheckoutRequestedIntegrationEvent.MessageType,
            new OrderCheckoutRequestedIntegrationEvent(
                orderId,
                new PerformanceId(Guid.CreateVersion7()),
                amountInCents,
                "EUR",
                "ada@example.com",
                "Ada Lovelace",
                expiresAt),
            orderId.ToString(),
            tenant);
        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        await api.RelayAsync(Cancellation);
        return await api.PaymentForOrderAsync(
            new OrderId(orderId.Value),
            tenant) ?? throw new InvalidOperationException(
            "No payment was started.");
    }

    /// <summary>The order's payment as stored, read in <paramref name="tenant"/>.</summary>
    public static async Task<Payment?> PaymentForOrderAsync(
        this PaymentsApi api,
        OrderId orderId,
        string tenant = PaymentsApi.Acme)
    {
        await using var scope = api.TenantScope(tenant);
        return await scope.ServiceProvider.GetRequiredService<IPaymentRepository>().FindByOrderAsync(
            orderId,
            Cancellation);
    }

    /// <summary>The payment as stored now.</summary>
    public static async Task<Payment> ReloadAsync(
        this PaymentsApi api,
        Payment payment,
        string tenant = PaymentsApi.Acme)
    {
        await using var scope = api.TenantScope(tenant);
        return await scope.ServiceProvider.GetRequiredService<IPaymentRepository>().GetAsync(payment.Id, Cancellation)
            ?? throw new InvalidOperationException($"Payment {payment.Id} is gone.");
    }

    /// <summary>
    /// Posts a notification to the webhook as the PSP does (raw body, signature header), anonymously.
    /// </summary>
    public static async Task<HttpResponseMessage> NotifyAsync(
        this PaymentsApi api,
        SignedNotification notification,
        string? signature = null)
    {
        using var client = api.CreateAnonymousClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri("/api/payments/webhooks/fake-psp", UriKind.Relative))
        {
            Content = new StringContent(notification.Body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation(FakePspWebhookSignature.Header, signature ?? notification.Signature);
        return await client.SendAsync(request, Cancellation);
    }

    /// <summary>
    /// A notification signed now with the host's secret, in <paramref name="tenant"/>'s merchant account.
    /// </summary>
    public static SignedNotification NotificationFor(
        this PaymentsApi api,
        Payment payment,
        string type = "session.paid",
        string? eventId = null,
        string? reason = null,
        string tenant = PaymentsApi.Acme) =>
        FakePspServer.Notification(
            PaymentsApi.WebhookSecret,
            payment.Id.Value,
            tenant,
            api.Time.GetUtcNow(),
            type,
            eventId,
            reason);
}
