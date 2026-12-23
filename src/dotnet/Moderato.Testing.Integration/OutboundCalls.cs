using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace Moderato.Testing.Integration;

// ADR-0029: no call leaves the machine unless the test stubbed it.
internal static class OutboundCalls
{
    // After the host's registrations, before the test's: a handler a test configures later replaces this one.
    internal static void RefuseRealCalls(IServiceCollection services) =>
        services.ConfigureAll<HttpClientFactoryOptions>(options => options.HttpMessageHandlerBuilderActions
            .Add(builder =>
        {
            if (builder.PrimaryHandler is HttpClientHandler or SocketsHttpHandler)
                builder.PrimaryHandler = new LoopbackOnlyHandler(builder.Name ?? "(unnamed)", builder.PrimaryHandler);
        }));
}
