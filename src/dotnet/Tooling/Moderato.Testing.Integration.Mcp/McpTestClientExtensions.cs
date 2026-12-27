using System.Diagnostics.CodeAnalysis;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using Moderato.AspNetCore.Mcp;
using Xunit;

namespace Moderato.Testing.Integration.Mcp;

/// <summary>The MCP client of the official SDK against the app in memory.</summary>
public static class McpTestClientExtensions
{
    /// <summary>The address the tools of a module are on in its own test host (<see cref="WithMcp"/>).</summary>
    public const string ModuleEndpoint = "/mcp";

    /// <summary>The module host offers the tools and resources of its modules on <see cref="ModuleEndpoint"/>, as an
    /// app does with <c>AddModeratoMcp()</c> and <c>MapModeratoMcp(...)</c>.</summary>
    /// <param name="builder">The builder of the module host.</param>
    /// <param name="configure">Choices of the host.</param>
    public static ModuleHostBuilder WithMcp(
        this ModuleHostBuilder builder,
        Action<ModeratoMcpOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder
            .ConfigureHost(host => host.AddModeratoMcp(configure))
            .MapEndpoints(app => app.MapModeratoMcp(ModuleEndpoint, mcp => mcp.AddModules()));
    }

    /// <summary>Connects an AI client as the user of <paramref name="client"/>; dispose it.</summary>
    /// <param name="client">A client of the test host; the AI client disposes it.</param>
    /// <param name="endpoint">The address, e.g. <c>/mcp</c> or <c>/t/acme/mcp</c>.</param>
    /// <param name="cancellationToken">Cancels connecting.</param>
    /// <exception cref="HttpRequestException">The app refuses the connection, e.g. 401 without a user.</exception>
    [SuppressMessage("Reliability", "CA2000", Justification = "The AI client disposes its transport.")]
    public static async Task<McpClient> ConnectMcpAsync(
        this HttpClient client,
        string endpoint,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(client.BaseAddress!, endpoint),
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            client,
            ownsHttpClient: true);
        try
        {
            // The first request starts the test host: a busy machine needs more than the 5 seconds of the probe.
            var options = new McpClientOptions { DiscoverProbeTimeout = Timeout.InfiniteTimeSpan };
            return await McpClient.CreateAsync(transport, options, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            await transport.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Fails unless the app refuses the call and hides the tool: the user has no permission for it, or it
    /// does not exist.</summary>
    /// <param name="client">The AI client.</param>
    /// <param name="tool">The name of the tool.</param>
    /// <param name="cancellationToken">Cancels the calls.</param>
    public static async Task AssertRefusedAsync(
        this McpClient client,
        string tool,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        var tools = await client.ListToolsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        Assert.DoesNotContain(tool, tools.Select(offered => offered.Name));
        await Assert.ThrowsAsync<McpProtocolException>(
            () => client.CallToolAsync(tool, cancellationToken: cancellationToken).AsTask()).ConfigureAwait(false);
    }
}
