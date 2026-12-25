using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Moderato.WebPush.Tests;

public sealed class WebPushRegistrationTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ServiceProvider Provider(Action<WebPushOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddModeratoWebPush(configure);
        return services.BuildServiceProvider();
    }

    private static SocketsHttpHandler PrimaryHandler(IServiceProvider provider)
    {
        var factory = provider.GetRequiredService<IHttpMessageHandlerFactory>();
        var handler = factory.CreateHandler(nameof(WebPushClient));
        while (handler is DelegatingHandler delegating)
            handler = delegating.InnerHandler!;
        return (SocketsHttpHandler)handler;
    }

    [Fact]
    public void Missing_options_fail_when_the_options_are_read()
    {
        using var provider = Provider(_ => { });

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<WebPushOptions>>().Value);
    }

    [Fact]
    public void The_registered_client_does_not_follow_redirects_or_proxies_and_checks_the_address_when_connecting()
    {
        using var provider = Provider(o => (o.PublicKey, o.PrivateKey, o.Subject) = ("p", "k", "mailto:a@example.com"));

        var handler = PrimaryHandler(provider);

        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseProxy);
        Assert.NotNull(handler.ConnectCallback);
    }

    [Fact]
    public async Task A_name_that_resolves_to_an_internal_address_is_refused()
    {
        await Assert.ThrowsAsync<HttpRequestException>(() => PushEndpoint.ResolvePublicAsync("localhost", Ct));
    }
}
