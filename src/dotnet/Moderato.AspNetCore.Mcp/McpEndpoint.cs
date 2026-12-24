using ModelContextProtocol.Server;

namespace Moderato.AspNetCore.Mcp;

// Endpoint metadata: what this endpoint offers. The SDK has one set of tools per app.
internal sealed class McpEndpoint(
    string pattern,
    McpServerPrimitiveCollection<McpServerTool> tools,
    McpServerResourceCollection resources
)
{
    public string Pattern { get; } = pattern;

    public IEnumerable<IMcpServerPrimitive> Primitives => tools.Concat<IMcpServerPrimitive>(resources);

    public void Fill(McpServerOptions options)
    {
        options.ToolCollection = tools.IsEmpty ? null : tools;
        options.ResourceCollection = resources.IsEmpty ? null : resources;
    }
}

internal sealed class McpEndpoints
{
    private readonly List<McpEndpoint> _endpoints = [];

    public IReadOnlyList<McpEndpoint> All => _endpoints;

    public void Add(McpEndpoint endpoint) => _endpoints.Add(endpoint);
}
