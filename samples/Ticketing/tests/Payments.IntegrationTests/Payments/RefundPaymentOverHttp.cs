using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Moderato.Testing.Integration;
using Payments.Application.Contracts;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Shared.Payments;
using Payments.IntegrationTests.Fixtures;

namespace Payments.IntegrationTests.Payments;

/// <summary>
/// <c>POST /api/payments/{paymentId}/refund</c>: the back office refunds a succeeded payment; the PSP pays it back
/// asynchronously.
/// </summary>
[Trait("Category", "slow")]
public sealed class RefundPaymentOverHttp(
    PaymentsApi api
) : IClassFixture<PaymentsApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<global::Payments.Domain.Payments.Payment> SucceededAsync()
    {
        var payment = await api.CheckedOutAsync();
        using var notified = await api.NotifyAsync(api.NotificationFor(payment));
        await notified.AssertStatusAsync(HttpStatusCode.OK);
        return payment;
    }

    private static Task<HttpResponseMessage> RefundAsync(
        HttpClient client,
        PaymentId paymentId,
        string key,
        string reason = "Customer complaint") =>
        client.SendAsync(
            HttpMethod.Post,
            $"/api/payments/{paymentId}/refund",
            new RefundPaymentRequest { Reason = reason },
            request => request.WithIdempotencyKey(key));

    [Fact]
    public async Task A_refund_is_accepted_then_paid_back_by_the_PSP_once_and_published_as_payment_refunded()
    {
        var payment = await SucceededAsync();
        using var office = api.BackOffice();
        var key = Guid.NewGuid().ToString();

        using var accepted = await RefundAsync(office, payment.Id, key);
        using var replayed = await RefundAsync(office, payment.Id, key);
        var refunded = (await PaymentsTables.ReadOutboxAsync(api.Database.ConnectionString, payment.OrderId.ToString()))
            .Where(row => row.Type == RefundRequestedIntegrationEvent.MessageType).ToList();
        await api.RelayAsync(Cancellation);
        var published = (await PaymentsTables.ReadOutboxAsync(
            api.Database.ConnectionString,
            payment.OrderId.ToString()))
            .Where(row => row.Type == PaymentRefundedIntegrationEvent.MessageType).ToList();

        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.Equal($"/api/payments/orders/{payment.OrderId}/payment", accepted.Headers.Location?.AbsolutePath);
        Assert.Equal("true", replayed.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Single(refunded);
        var call = Assert.Single(api.Psp.CallsTo("/refunds"), c => c.IdempotencyKey == $"refund-{payment.Id}");
        Assert.Equal(5000, JsonElement.Parse(call.Body!).GetProperty("amountInCents").GetInt32());
        var stored = await api.ReloadAsync(payment);
        Assert.Equal((PaymentState.Refunded, "Customer complaint"), (stored.State, stored.RefundReason));
        Assert.Equal(5000, Assert.Single(published).BodyJson.GetProperty("amountInCents").GetInt32());
    }

    [Fact]
    public async Task A_pending_payment_cannot_be_refunded_translated_for_the_caller()
    {
        var payment = await api.CheckedOutAsync();
        using var office = api.BackOffice();
        office.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue("nl-BE"));

        using var response = await RefundAsync(office, payment.Id, Guid.NewGuid().ToString());

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "payments.not-refundable");
        Assert.Equal("De betaling is nog niet voltooid.", problem.Detail);
    }

    [Fact]
    public async Task An_unknown_or_another_tenants_payment_is_404_and_without_the_permission_it_is_forbidden()
    {
        var payment = await SucceededAsync();
        using var globexOffice = api.BackOffice(PaymentsApi.Globex);
        using var reader = api.Client(PaymentsApi.Acme, "reader@acme", PaymentsPermissions.Read);

        using var unknown = await RefundAsync(api.BackOffice(), PaymentId.New(api.Time), Guid.NewGuid().ToString());
        using var elsewhere = await RefundAsync(globexOffice, payment.Id, Guid.NewGuid().ToString());
        using var forbidden = await RefundAsync(reader, payment.Id, Guid.NewGuid().ToString());

        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "payments.not-found");
        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.Forbidden), (elsewhere.StatusCode, forbidden.StatusCode));
    }

    [Fact]
    public async Task A_refund_without_a_reason_is_a_validation_problem_on_the_field()
    {
        var payment = await SucceededAsync();
        using var office = api.BackOffice();

        using var response = await RefundAsync(office, payment.Id, Guid.NewGuid().ToString(), reason: "");

        await response.AssertValidationProblemAsync(nameof(RefundPaymentRequest.Reason));
    }

    [Fact]
    public async Task The_refund_is_audited_and_found_through_the_audit_module_for_its_tenant_only()
    {
        var payment = await SucceededAsync();
        using var office = api.BackOffice();
        using var accepted = await RefundAsync(
            office,
            payment.Id,
            Guid.NewGuid().ToString(),
            reason: $"Audit check {payment.Id}");
        await api.RelayAsync(Cancellation);
        await api.RelayAsync(Cancellation);
        using var auditor = api.Client(PaymentsApi.Acme, "auditor@acme", "audit.records.read");
        using var globexAuditor = api.Client(PaymentsApi.Globex, "auditor@globex", "audit.records.read");

        using var found = await auditor.QueryAsync(
            "/api/moderato/audit/records",
            new { module = "payments", entityType = "payment", entityId = payment.Id.ToString(), pageSize = 100 });
        using var elsewhere = await globexAuditor.QueryAsync(
            "/api/moderato/audit/records",
            new { module = "payments", entityType = "payment", entityId = payment.Id.ToString(), pageSize = 100 });

        await found.AssertStatusAsync(HttpStatusCode.OK);
        var body = await found.Content.ReadAsStringAsync(Cancellation);
        Assert.Contains("audit.payments.refund-requested", body, StringComparison.Ordinal);
        Assert.Contains($"Audit check {payment.Id}", body, StringComparison.Ordinal);
        Assert.DoesNotContain(
            $"Audit check {payment.Id}",
            await elsewhere.Content.ReadAsStringAsync(Cancellation),
            StringComparison.Ordinal);
    }
}
