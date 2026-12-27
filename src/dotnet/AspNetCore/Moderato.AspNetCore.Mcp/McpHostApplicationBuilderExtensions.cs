using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Validation;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Localization;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.Mcp;

/// <summary>Lets AI clients (Claude, Codex) use the app over MCP, on the official SDK (ADR-0067).</summary>
public static class McpHostApplicationBuilderExtensions
{
    /// <summary>Adds the MCP server: Streamable HTTP without sessions, a permission and an audit record per call. It
    /// opens nothing yet: <see cref="McpEndpointRouteBuilderExtensions.MapModeratoMcp"/> does.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Choices of the host.</param>
    /// <returns>The SDK's builder, for its own options and filters.</returns>
    public static IMcpServerBuilder AddModeratoMcp(
        this IHostApplicationBuilder builder,
        Action<ModeratoMcpOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;
        if (configure is not null)
            services.Configure(configure);

        var mcp = services.AddMcpServer();
        if (services.Any(service => service.ServiceType == typeof(McpEndpoints)))
            return mcp;

        services.AddSingleton(_ => new McpEndpoints());
        services.AddSingleton<MatcherPolicy>(_ => new HostBeforeMethod());
        services.AddSingleton(provider => new McpJson(
            provider.GetRequiredService<IOptions<JsonOptions>>(),
            provider.GetServices<IStronglyTypedValueCatalog>()));
        services.AddSingleton(provider => new PrimitiveFactory(
            provider,
            provider.GetRequiredService<McpJson>(),
            provider.GetRequiredService<IOptions<PermissionOptions>>()));
        services.AddSingleton(provider => new ProblemText(
            provider.GetRequiredService<DomainErrorLocalizer>(),
            provider.GetRequiredService<JsonStringLocalizerFactory>()));
        services.AddSingleton(provider => new ToolArguments(
            provider.GetRequiredService<McpJson>(),
            provider.GetRequiredService<ProblemText>(),
            provider.GetRequiredService<IOptions<ValidationOptions>>()));
        services.AddModeratoAuditing();
        services.AddMetrics();
        services.AddHttpContextAccessor();
        services.AddScoped(provider => new AppLinks(provider));
        services.AddSingleton(provider => new ToolMetrics(provider.GetRequiredService<IMeterFactory>()));
        services.AddSingleton(provider => new ToolAudit(
            provider.GetRequiredService<McpEndpoints>(),
            provider.GetRequiredService<IAuditScopeFactory>(),
            provider.GetRequiredService<IOptions<ModeratoMcpOptions>>()));
        services.AddSingleton<IHostedService>(provider => new McpEndpointCheck(
            provider,
            provider.GetRequiredService<McpEndpoints>(),
            provider.GetRequiredService<IOptions<ModeratoMcpOptions>>(),
            provider.GetRequiredService<ILogger<McpEndpointCheck>>()));
        services.AddModeratoEndpoints();
        services.AddModeratoProblemDetails();
        services.Configure<ModeratoLocalizationOptions>(
            options => options.AddFrameworkResources(typeof(IModuleWithMcp).Assembly));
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
        mcp
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .AddAuthorizationFilters()
            .WithRequestFilters(filters => filters
                .AddCallToolFilter(ObserveCalls.Audit)
                .AddCallToolFilter(AnswerErrors.OfTool)
                .AddReadResourceFilter(AnswerErrors.OfResource));
#pragma warning disable MCPEXP002 // AddAuthorizationFilters() is there; only what comes before it sees a refused call.
        services.PostConfigure<McpServerOptions>(
            options => options.Filters.Request.CallToolWithAlternateFilters.Insert(0, ObserveCalls.Measure));
#pragma warning restore MCPEXP002
        services.PostConfigure<McpServerOptions>(
            options => options.Filters.Request.ReadResourceFilters.Insert(0, RefusedInApp.OfResource));
        return mcp;
    }
}
