using System.Net;
using Moderato.Testing.Integration;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Shared.Payments;
using Ticketing.FlowTests.Fixtures;

namespace Ticketing.FlowTests.Flows;

[Trait("Category", "slow")]
public sealed class AuditingARefund(
    TicketingApi api
) : IClassFixture<TicketingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_refund_and_its_reason_are_found_in_the_audit_log_of_its_tenant_only()
    {
        var performanceId = await api.OnSaleAsync();
        using var buyer = api.Customer("flow-buyer-8");
        var orderId = await buyer.HoldAsync(performanceId, "S1");
        var payment = await api.CheckOutAsync(buyer, orderId);
        using var paid = await api.PspNotifiesAsync(payment);
        using var office = api.BackOffice();
        var reason = $"Audit check {payment.PaymentId}";

        using var accepted = await office.PostWithKeyAsync(
            $"/api/payments/{payment.PaymentId}/refund",
            new RefundPaymentRequest { Reason = reason });
        await accepted.AssertStatusAsync(HttpStatusCode.Accepted);
        await api.SettleAsync(
            async () => (await buyer.FindPaymentAsync(orderId))!.State == PaymentState.Refunded
                && (await ChangesAsync(payment.PaymentId, TicketingApi.Acme)).Contains(
                    reason,
                    StringComparison.Ordinal),
            Cancellation);

        Assert.Contains(
            "audit.payments.refund-requested",
            await ChangesAsync(payment.PaymentId, TicketingApi.Acme),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            reason,
            await ChangesAsync(payment.PaymentId, TicketingApi.Globex),
            StringComparison.Ordinal);
    }

    private async Task<string> ChangesAsync(PaymentId paymentId, string tenant)
    {
        using var auditor = api.Client(tenant, $"auditor@{tenant}", "payments.audit.read-changes");
        using var response = await auditor.QueryAsync(
            "/api/moderato/audit/records",
            new { module = "payments", entityType = "payment", entityId = paymentId.ToString(), pageSize = 100 });
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(Cancellation);
    }
}
