using System.Net;
using Moderato.Testing.Integration;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Shared.Payments;
using Payments.IntegrationTests.Fixtures;

namespace Payments.IntegrationTests.Payments;

/// <summary>
/// <c>GET|HEAD /api/payments/orders/{orderId}/payment</c>: the buyer finds where to pay; the back office every payment;
/// others nothing.
/// </summary>
[Trait("Category", "slow")]
public sealed class GetPaymentForOrderOverHttp(
    PaymentsApi api
) : IClassFixture<PaymentsApi>
{
    [Fact]
    public async Task The_buyer_reads_their_orders_payment_with_the_PSP_page_to_pay_on_and_its_ETag()
    {
        var payment = await api.CheckedOutAsync(customerId: "buyer-get-1");
        using var buyer = api.Customer("buyer-get-1");

        using var response = await buyer.SendAsync(HttpMethod.Get, $"/api/payments/orders/{payment.OrderId}/payment");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        var read = await response.ReadAsync<PaymentResponse>();
        Assert.Equal(
            (payment.Id, PaymentState.Pending, 5000, "EUR"),
            (read.PaymentId, read.State, read.AmountInCents, read.Currency));
        Assert.Equal(payment.RedirectUrl, read.RedirectUrl);
        var etag = response.AssertETag();
        using var notModified = await buyer.SendAsync(
            HttpMethod.Get,
            $"/api/payments/orders/{payment.OrderId}/payment",
            configure: r => r.WithIfNoneMatch(etag));
        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
        using var head = await buyer.SendAsync(HttpMethod.Head, $"/api/payments/orders/{payment.OrderId}/payment");
        Assert.Equal(
            (HttpStatusCode.OK, 0L),
            (
                head.StatusCode,
                (await head.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).LongLength));
    }

    [Fact]
    public async Task Another_customers_payment_does_not_exist_and_the_back_office_reads_every_payment()
    {
        var payment = await api.CheckedOutAsync(customerId: "buyer-get-2");
        using var someoneElse = api.Customer("buyer-get-3");
        using var office = api.BackOffice();

        using var hidden = await someoneElse.SendAsync(
            HttpMethod.Get,
            $"/api/payments/orders/{payment.OrderId}/payment");
        using var seen = await office.SendAsync(HttpMethod.Get, $"/api/payments/orders/{payment.OrderId}/payment");

        await hidden.AssertProblemAsync(HttpStatusCode.NotFound, "payments.not-found");
        await seen.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Another_tenants_payment_does_not_exist_and_without_a_user_it_is_unauthorized()
    {
        var payment = await api.CheckedOutAsync();
        using var globexOffice = api.BackOffice(PaymentsApi.Globex);
        using var anonymous = api.CreateAnonymousClient();

        using var elsewhere = await globexOffice.SendAsync(
            HttpMethod.Get,
            $"/api/payments/orders/{payment.OrderId}/payment");
        using var nobody = await anonymous.SendAsync(HttpMethod.Get, $"/api/payments/orders/{payment.OrderId}/payment");

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.Unauthorized), (elsewhere.StatusCode, nobody.StatusCode));
    }
}
