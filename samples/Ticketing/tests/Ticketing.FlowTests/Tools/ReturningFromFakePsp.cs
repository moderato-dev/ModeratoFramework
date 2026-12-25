extern alias fakePsp;

using System.Net;
using fakePsp::FakePsp;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Ticketing.FlowTests.Tools;

public sealed class ReturningFromFakePsp : IDisposable
{
    private const string OrderPage = "https://ticketing.test/booking/orders/42";

    private readonly WebApplicationFactory<CheckoutSession> _psp = new WebApplicationFactory<CheckoutSession>()
        .WithWebHostBuilder(host => host
            .UseSetting(WebhookSettings.WebhookSecretKey, "return-tests-webhook-secret")
            // nobody listens: the webhook is lost, the buyer goes back anyway
            .UseSetting(
                ConfigurationPath.Combine(FakePspSettings.Section, nameof(FakePspSettings.CallbackUrl)),
                "http://127.0.0.1:1/"));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private HttpClient Buyer() =>
        _psp.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static Task<HttpResponseMessage> OpenAsync(HttpClient client, string? returnUrl)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/sessions", UriKind.Relative))
        {
            Content = JsonContent.Create(new
            {
                reference = "payment-1",
                merchantAccount = "acme",
                amountInCents = 2500,
                currency = "EUR",
                returnUrl,
            }),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return client.SendAsync(request, Cancellation);
    }

    [Theory]
    [InlineData("pay")]
    [InlineData("decline")]
    public async Task After_paying_or_declining_the_buyer_is_back_at_the_order(string choice)
    {
        using var buyer = Buyer();
        using var session = await OpenAsync(buyer, OrderPage);

        using var answer = await buyer.PostAsync(
            new Uri($"{session.Headers.Location}/{choice}"),
            content: null,
            Cancellation);

        Assert.Equal((HttpStatusCode.Redirect, new Uri(OrderPage)), (answer.StatusCode, answer.Headers.Location));
    }

    [Fact]
    public async Task A_finished_session_links_back_to_the_order()
    {
        using var buyer = Buyer();
        using var session = await OpenAsync(buyer, OrderPage);
        using var paid = await buyer.PostAsync(new Uri($"{session.Headers.Location}/pay"), content: null, Cancellation);

        var page = await buyer.GetStringAsync(session.Headers.Location, Cancellation);

        Assert.Contains($"data-testid=\"psp-return\" href=\"{OrderPage}\"", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("/booking/orders/42")]
    public async Task A_return_url_that_is_not_a_web_address_is_refused(string address)
    {
        using var merchant = Buyer();

        using var response = await OpenAsync(merchant, address);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public void Dispose() => _psp.Dispose();
}
