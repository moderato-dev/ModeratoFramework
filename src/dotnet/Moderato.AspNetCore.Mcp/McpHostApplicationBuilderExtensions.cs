using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.Mcp;

/// <summary>Lets AI clients (Claude, Codex) use the app over MCP, on the official SDK (ADR-0067).</summary>
public static class McpHostApplicationBuilderExtensions
{
    /// <summary>Adds the MCP server: Streamable HTTP without sessions, and a permission per tool. It opens nothing yet:
    /// choose the address and the tools with
    /// <see cref="McpEndpointRouteBuilderExtensions.MapModeratoMcp"/>.</summary>
    /// <param name="builder">The host builder.</param>
    /// <returns>The SDK's builder, for its own options and filters.</returns>
    public static IMcpServerBuilder AddModeratoMcp(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;
        var mcp = services.AddMcpServer();
        if (services.Any(service => service.ServiceType == typeof(McpEndpoints)))
            return mcp;

        services.AddSingleton(_ => new McpEndpoints());
        services.AddSingleton(provider => new PrimitiveFactory(provider));
        services.AddSingleton<IHostedService>(
            provider => new McpEndpointCheck(provider, provider.GetRequiredService<McpEndpoints>()));
        services.AddModeratoEndpoints();
        services.Configure<PermissionOptions>(options => options.AddRequest<MessageContext>(call => call.Services));
        services.PostConfigure<HttpServerTransportOptions>(options =>
        {
            var configured = options.ConfigureSessionOptions;
            options.ConfigureSessionOptions = async (context, server, cancellationToken) =>
            {
                context.GetEndpoint()?.Metadata.GetMetadata<McpEndpoint>()?.Fill(server);
                if (configured is not null)
                    await configured(context, server, cancellationToken);
            };
        });
        return mcp
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .AddAuthorizationFilters();
    }
}
