using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.WebPush;

/// <summary>Registers web push.</summary>
public static class WebPushServiceCollectionExtensions
{
    /// <summary>Adds <see cref="WebPushClient"/> with validated options.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configure">Sets the options, for example from <see cref="WebPushOptions.SectionName"/>.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoWebPush(
        this IServiceCollection services,
        Action<WebPushOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        services.AddOptions<WebPushOptions>().Configure(configure).Validate(
            o => new[] { o.PublicKey, o.PrivateKey, o.Subject }.All(v => !string.IsNullOrWhiteSpace(v)),
            "Moderato:WebPush needs PublicKey, PrivateKey and Subject.").ValidateOnStart();
        services.AddHttpClient<WebPushClient>()
            .ConfigurePrimaryHttpMessageHandler(CreateHandler)
            .AddTypedClient((http, provider) =>
            {
                var o = provider.GetRequiredService<IOptions<WebPushOptions>>().Value;
                var keys = VapidKeys.FromBase64Url(o.PublicKey, o.PrivateKey);
                return new WebPushClient(http, keys, o.Subject, provider.GetService<TimeProvider>());
            });
        return services;
    }

    // No proxy: with one, ConnectCallback would see the proxy host and not check the push host.
    // Hosts that need an egress proxy must allow the push services at the network level.
    internal static SocketsHttpHandler CreateHandler() => new()
    {
        // A push service never redirects; a redirect could lead inward.
        AllowAutoRedirect = false,
        UseProxy = false,
        ConnectCallback = PushEndpoint.ConnectPublicAsync,
    };
}
