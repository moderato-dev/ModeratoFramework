using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace Moderato.Testing.Integration;

/// <summary>
/// The outbound HTTP rule of every test host (ADR-0029): no call leaves the machine unless the test stubbed it.
/// </summary>
internal static class OutboundCalls
{
    /// <summary>
    /// After the host's registrations, before the test's: a client whose handler is still the real network one only
    /// reaches loopback addresses; a handler a test configured (registered later) replaces this one.
    /// </summary>
    /// <param name="services">The host's services.</param>
    internal static void RefuseRealCalls(IServiceCollection services) =>
        services.ConfigureAll<HttpClientFactoryOptions>(options => options.HttpMessageHandlerBuilderActions
            .Add(builder =>
        {
            if (builder.PrimaryHandler is HttpClientHandler or SocketsHttpHandler)
                builder.PrimaryHandler = new LoopbackOnlyHandler(builder.Name ?? "(unnamed)", builder.PrimaryHandler);
        }));
}
