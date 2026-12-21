using System.Net;
using Moderato.Testing.Integration;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Shared.Payments;
using Payments.IntegrationTests.Fixtures;

namespace Payments.IntegrationTests.Payments;

/// <summary>
/// The webhook <c>POST /api/payments/webhooks/fake-psp</c>: anonymous, authenticated by the HMAC signature of the raw
/// body, in the tenant of the signed merchant account, applied once per event ID.
/// </summary>
[Trait("Category", "slow")]
public sealed class ReceivingPspNotifications(
    PaymentsApi api
) : IClassFixture<PaymentsApi>
{
    [Fact]
    public async Task A_signed_paid_notification_succeeds_the_payment_and_publishes_payment_succeeded()
    {
        var payment = await api.CheckedOutAsync(amountInCents: 3700);

        using var response = await api.NotifyAsync(api.NotificationFor(payment));

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(PaymentState.Succeeded, (await api.ReloadAsync(payment)).State);
        var succeeded = Assert.Single(
            await PaymentsTables.ReadOutboxAsync(api.Database.ConnectionString, payment.OrderId.ToString()),
            row => row.Type == PaymentSucceededIntegrationEvent.MessageType);
        Assert.Equal((payment.OrderId.Value, payment.Id.Value, 3700), (
            succeeded.BodyJson.GetProperty("orderId").GetGuid(),
            succeeded.BodyJson.GetProperty("paymentId").GetGuid(),
            succeeded.BodyJson.GetProperty("amountInCents").GetInt32()));
        Assert.Equal(PaymentsApi.Acme, succeeded.HeaderValues["tenant-id"]);
    }

    [Fact]
    public async Task A_declined_notification_fails_the_payment_and_publishes_payment_failed_with_the_reason()
    {
        var payment = await api.CheckedOutAsync();

        using var response = await api.NotifyAsync(
            api.NotificationFor(payment, "session.declined", reason: "card-declined"));

        await response.AssertStatusAsync(HttpStatusCode.OK);
        var stored = await api.ReloadAsync(payment);
        Assert.Equal((PaymentState.Failed, "card-declined"), (stored.State, stored.FailureReason));
        var failed = Assert.Single(
            await PaymentsTables.ReadOutboxAsync(api.Database.ConnectionString, payment.OrderId.ToString()),
            row => row.Type == PaymentFailedIntegrationEvent.MessageType);
        Assert.Equal("card-declined", failed.BodyJson.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task The_same_notification_twice_is_acknowledged_twice_and_applied_once()
    {
        var payment = await api.CheckedOutAsync();
        var notification = api.NotificationFor(payment, eventId: $"evt_{Guid.NewGuid():N}");

        using var first = await api.NotifyAsync(notification);
        using var second = await api.NotifyAsync(notification);

        await first.AssertStatusAsync(HttpStatusCode.OK);
        await second.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Single(await PaymentsTables.ReadOutboxAsync(api.Database.ConnectionString, payment.OrderId.ToString()),
            row => row.Type == PaymentSucceededIntegrationEvent.MessageType);
    }

    [Fact]
    public async Task A_bad_signature_is_401_without_detail_and_changes_nothing()
    {
        var payment = await api.CheckedOutAsync();
        var notification = api.NotificationFor(payment);
        var forged = FakePspServer.Notification(
            "not-the-shared-secret!!",
            payment.Id.Value,
            PaymentsApi.Acme,
            api.Time.GetUtcNow());

        using var tampered = await api.NotifyAsync(
            notification with {
                Body = notification.Body.Replace("session.paid", "session.declined", StringComparison.Ordinal)
            });
        using var wrongSecret = await api.NotifyAsync(forged);
        using var missing = await api.NotifyAsync(notification, signature: "");

        foreach (var response in new[] { tampered, wrongSecret, missing })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.DoesNotContain(
                "signature",
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
                StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(PaymentState.Pending, (await api.ReloadAsync(payment)).State);
    }

    [Fact]
    public async Task A_notification_signed_outside_the_tolerance_is_refused_as_a_replay()
    {
        var payment = await api.CheckedOutAsync();
        var stale = FakePspServer.Notification(
            PaymentsApi.WebhookSecret,
            payment.Id.Value,
            PaymentsApi.Acme,
            api.Time.GetUtcNow().AddMinutes(-6));

        using var response = await api.NotifyAsync(stale);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(PaymentState.Pending, (await api.ReloadAsync(payment)).State);
    }

    [Fact]
    public async Task A_notification_for_an_unknown_payment_or_account_is_acknowledged_so_the_PSP_stops_retrying()
    {
        var payment = await api.CheckedOutAsync();
        var unknownPayment = FakePspServer.Notification(
            PaymentsApi.WebhookSecret,
            Guid.CreateVersion7(),
            PaymentsApi.Acme,
            api.Time.GetUtcNow());
        var otherTenant = FakePspServer.Notification(
            PaymentsApi.WebhookSecret,
            payment.Id.Value,
            PaymentsApi.Globex,
            api.Time.GetUtcNow());
        var unknownAccount = FakePspServer.Notification(
            PaymentsApi.WebhookSecret,
            payment.Id.Value,
            "no-such-organiser",
            api.Time.GetUtcNow());

        using var first = await api.NotifyAsync(unknownPayment);
        using var second = await api.NotifyAsync(otherTenant);
        using var third = await api.NotifyAsync(unknownAccount);

        Assert.Equal(
            (HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK),
            (first.StatusCode, second.StatusCode, third.StatusCode));
        Assert.Equal(PaymentState.Pending, (await api.ReloadAsync(payment)).State);
    }
}
