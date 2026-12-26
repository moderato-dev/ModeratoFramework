using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Context;
using Moderato.Modularity;

namespace Moderato.AspNetCore.Mcp;

/// <summary>Puts tools of the modules on an address.</summary>
public static class McpEndpointRouteBuilderExtensions
{
    /// <summary>One MCP endpoint, e.g. <c>/mcp</c>, with the modules or tools of <paramref name="configure"/>. It takes
    /// an access token of the app, and shows and accepts only the tools the permissions of the caller allow. A host of
    /// its own: <c>/</c>, with <c>RequireHost("mcp.example.com")</c> on the result.</summary>
    /// <exception cref="InvalidOperationException">Nothing to offer, or a tool without permission.</exception>
    public static IEndpointConventionBuilder MapModeratoMcp(
        this IEndpointRouteBuilder app,
        [StringSyntax("Route")] string pattern,
        Action<McpEndpointBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        ArgumentNullException.ThrowIfNull(configure);

        var services = app.ServiceProvider;
        var endpoints = services.GetService<McpEndpoints>()
            ?? throw new InvalidOperationException("Add builder.AddModeratoMcp() before MapModeratoMcp(...).");
        if (services.GetServices<McpServerTool>().Any() || services.GetServices<McpServerResource>().Any())
        {
            throw new InvalidOperationException(
                "A tool or resource is registered for the whole app (WithTools, WithResources), so on no endpoint: "
                + "name it in a module (IModuleWithMcp).");
        }

        var builder = new McpEndpointBuilder(
            services.GetRequiredService<PrimitiveFactory>(),
            services.GetService<IModuleRegistry>()?.Modules ?? []);
        configure(builder);
        var endpoint = builder.Build(pattern);
        endpoints.Add(endpoint);
        return app.MapMcp(pattern)
            .WithMetadata(endpoint)
            .WithWorkChannel(WorkChannels.Mcp)
            .RequireAccessToken()
            .ExcludeFromDescription();
    }
}
