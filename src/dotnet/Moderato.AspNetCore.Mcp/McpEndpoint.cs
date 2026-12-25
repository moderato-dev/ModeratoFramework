using ModelContextProtocol.Server;

namespace Moderato.AspNetCore.Mcp;

// Endpoint metadata: what this endpoint offers. The SDK has one set of tools per app.
internal sealed class McpEndpoint(
    string pattern,
    McpServerPrimitiveCollection<McpServerTool> tools,
    McpServerResourceCollection resources,
    IReadOnlyDictionary<McpServerTool, string> modules
)
{
    public string Pattern { get; } = pattern;

    public IEnumerable<IMcpServerPrimitive> Primitives => tools.Concat<IMcpServerPrimitive>(resources);

    // The module of each tool.
    public IReadOnlyDictionary<McpServerTool, string> Modules { get; } = modules;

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

    public string? ModuleOf(McpServerTool tool) =>
        _endpoints.Select(endpoint => endpoint.Modules.GetValueOrDefault(tool))
            .FirstOrDefault(name => name is not null);

    public void Add(McpEndpoint endpoint) => _endpoints.Add(endpoint);
}
