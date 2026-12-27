using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Messaging;
using Moderato.Testing.Integration;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Infrastructure.FakePsp;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Application.Contracts.Orders.Responses;
using PerformanceId = Reservations.Domain.Shared.Seatings.PerformanceId;
using ReservationsOrderId = Reservations.Domain.Shared.Orders.OrderId;
using ReservationsOrderState = Reservations.Domain.Shared.Orders.OrderState;

namespace Payments.IntegrationTests.Fixtures;

public static class PaymentsCalls
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> QueryAsync(this HttpClient client, string route, object query) =>
        client.SendAsync(new HttpMethod(HttpMethods.Query), route, query);

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(
            PaymentsJson.Options,
            Cancellation) ?? throw new InvalidOperationException("Empty body.");

    public static async Task<DeliveryResult> DeliverAsync<TEvent>(
        this PaymentsApi api,
        TEvent integrationEvent,
        string tenant = PaymentsApi.Acme,
        Guid? messageId = null)
        where TEvent : class, IIntegrationEvent<TEvent> =>
        Assert.Single(
            await api.Host.DeliverAsync(
                integrationEvent,
                tenant,
                messageId ?? Guid.CreateVersion7(),
                Cancellation));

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
            new OrderCheckoutRequestedIntegrationEvent(
                orderId,
                new PerformanceId(Guid.CreateVersion7()),
                amountInCents,
                "EUR",
                "ada@example.com",
                "Ada Lovelace",
                expiresAt),
            tenant);
        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        await api.RelayAsync(Cancellation);
        return await api.PaymentForOrderAsync(
            new OrderId(orderId.Value),
            tenant) ?? throw new InvalidOperationException(
            "No payment was started.");
    }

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

    public static async Task<Payment> ReloadAsync(
        this PaymentsApi api,
        Payment payment,
        string tenant = PaymentsApi.Acme)
    {
        await using var scope = api.TenantScope(tenant);
        return await scope.ServiceProvider.GetRequiredService<IPaymentRepository>().GetAsync(payment.Id, Cancellation)
            ?? throw new InvalidOperationException($"Payment {payment.Id} is gone.");
    }

    public static async Task<HttpResponseMessage> NotifyAsync(
        this PaymentsApi api,
        SignedNotification notification,
        string? signature = null)
    {
        using var client = api.CreateAnonymousClient();
        return await client.SendAsync(
            HttpMethod.Post,
            "/api/payments/webhooks/fake-psp",
            new StringContent(notification.Body, Encoding.UTF8, "application/json"),
            request => request.Headers.TryAddWithoutValidation(
                FakePspWebhookSignature.Header,
                signature ?? notification.Signature));
    }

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
