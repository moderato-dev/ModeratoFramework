using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Http;

/// <summary>
/// Outbound authentication for a client added with <c>AddModeratoHttpClient</c>. One method per client; it runs on
/// every attempt.
/// </summary>
public static class ModeratoHttpClientBuilderExtensions
{
    /// <summary>
    /// Sets <c>Authorization</c> from the registered <see cref="IOutboundTokenProvider"/> (client credentials, managed
    /// identity, token exchange). Replaces any <c>Authorization</c> the request carried: the token of the incoming
    /// request is never forwarded.
    /// </summary>
    public static IHttpClientBuilder AddOutboundTokenAuthentication(this IHttpClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var name = builder.Name;
        return builder.AddHttpMessageHandler(
            services => new TokenAuthenticationHandler(name, services.GetRequiredService<IOutboundTokenProvider>()));
    }

    /// <summary>
    /// Sends an API key in <paramref name="headerName"/>. <paramref name="apiKey"/> runs per call, so a rotated secret
    /// (Key Vault through configuration) takes effect without a restart. The key is never logged.
    /// </summary>
    /// <param name="builder">The client.</param>
    /// <param name="headerName">The header, for example <c>X-Api-Key</c>.</param>
    /// <param name="apiKey">Reads the key, for example from <c>IConfiguration</c>.</param>
    public static IHttpClientBuilder AddApiKeyAuthentication(
        this IHttpClientBuilder builder,
        string headerName,
        Func<IServiceProvider, string> apiKey)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(headerName);
        ArgumentNullException.ThrowIfNull(apiKey);
        return builder.AddHttpMessageHandler(
            services => new ApiKeyAuthenticationHandler(headerName, () => apiKey(services)));
    }
}
