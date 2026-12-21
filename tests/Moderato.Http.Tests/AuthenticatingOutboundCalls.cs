using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Http.Tests;

public sealed class AuthenticatingOutboundCalls
{
    private sealed class CountingTokens : IOutboundTokenProvider
    {
        public int Issued { get; private set; }

        public List<string> Asked { get; } = [];

        public ValueTask<OutboundToken> GetTokenAsync(string clientName, CancellationToken cancellationToken)
        {
            Asked.Add(clientName);
            return ValueTask.FromResult(new OutboundToken($"token-{++Issued}"));
        }
    }

    [Fact]
    public async Task A_token_provider_sets_the_bearer_token_of_our_application()
    {
        var tokens = new CountingTokens();
        await using var outbound = await Outbound.StartAsync(
            builder: client => client.AddOutboundTokenAuthentication(),
            services: services => services.AddSingleton(tokens).AddSingleton<IOutboundTokenProvider>(tokens));

        await outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal("Bearer token-1", outbound.Network.Headers.Single()["Authorization"]);
        Assert.Equal([Outbound.ClientName], tokens.Asked);
    }

    [Fact]
    public async Task Every_retry_asks_for_a_token_again_so_an_expired_one_is_replaced()
    {
        var tokens = new CountingTokens();
        await using var outbound = await Outbound.StartAsync(
            builder: client => client.AddOutboundTokenAuthentication(),
            services: services => services.AddSingleton<IOutboundTokenProvider>(tokens).AddSingleton(tokens));
        outbound.Network.Then(HttpStatusCode.ServiceUnavailable).Then(HttpStatusCode.OK);

        await outbound.RunAsync(
            outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken));

        Assert.Equal(
            ["Bearer token-1", "Bearer token-2"],
            outbound.Network.Headers.Select(headers => headers["Authorization"]));
    }

    [Fact]
    public async Task The_token_of_the_incoming_request_is_replaced_never_forwarded()
    {
        var tokens = new CountingTokens();
        await using var outbound = await Outbound.StartAsync(
            builder: client => client.AddOutboundTokenAuthentication(),
            services: services => services.AddSingleton<IOutboundTokenProvider>(tokens).AddSingleton(tokens));
        using var request = new HttpRequestMessage(HttpMethod.Get, "orders");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "the-users-own-token");

        await outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(
            "the-users-own-token",
            outbound.Network.Headers.Single()["Authorization"],
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_custom_scheme_is_used_as_given()
    {
        var provider = new FixedToken(new OutboundToken("abc", "Token"));
        await using var outbound = await Outbound.StartAsync(
            builder: client => client.AddOutboundTokenAuthentication(),
            services: services => services.AddSingleton<IOutboundTokenProvider>(provider).AddSingleton(provider));

        await outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal("Token abc", outbound.Network.Headers.Single()["Authorization"]);
    }

    private sealed class FixedToken(
        OutboundToken token
    ) : IOutboundTokenProvider
    {
        public ValueTask<OutboundToken> GetTokenAsync(string clientName, CancellationToken cancellationToken) =>
            ValueTask.FromResult(token);
    }

    [Fact]
    public async Task An_API_key_is_sent_in_its_header_and_read_again_for_every_call_so_a_rotated_key_takes_effect()
    {
        var key = "key-1";
        await using var outbound = await Outbound.StartAsync(
            builder: client => client.AddApiKeyAuthentication("X-Api-Key", _ => key));

        await outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken);
        key = "key-2";
        await outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(["key-1", "key-2"], outbound.Network.Headers.Select(headers => headers["X-Api-Key"]));
    }

    [Fact]
    public async Task An_API_key_overrides_a_value_the_request_already_carried()
    {
        await using var outbound = await Outbound.StartAsync(
            builder: client => client.AddApiKeyAuthentication("X-Api-Key", _ => "ours"));
        using var request = new HttpRequestMessage(HttpMethod.Get, "orders");
        request.Headers.Add("X-Api-Key", "theirs");

        await outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("ours", outbound.Network.Headers.Single()["X-Api-Key"]);
    }

    [Fact]
    public void A_token_prints_without_its_value()
    {
        var token = new OutboundToken("super-secret");

        Assert.DoesNotContain("super-secret", token.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("super-secret", $"{token}", StringComparison.Ordinal);
    }
}
