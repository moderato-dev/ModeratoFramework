using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Matching;

namespace Moderato.AspNetCore.Mcp;

// Routing looks at the method before the host: an MCP endpoint on "/" of its own host would answer 405 on the start
// page of every other host.
internal sealed class HostBeforeMethod : MatcherPolicy, INodeBuilderPolicy
{
    private readonly HostMatcherPolicy _hosts = new();

    public override int Order => new HttpMethodMatcherPolicy().Order - 1;

    public bool AppliesToEndpoints(IReadOnlyList<Endpoint> endpoints) =>
        endpoints.Any(endpoint => endpoint.Metadata.GetMetadata<McpEndpoint>() is not null)
        && ((INodeBuilderPolicy)_hosts).AppliesToEndpoints(endpoints);

    public IReadOnlyList<PolicyNodeEdge> GetEdges(IReadOnlyList<Endpoint> endpoints) => _hosts.GetEdges(endpoints);

    public PolicyJumpTable BuildJumpTable(int exitDestination, IReadOnlyList<PolicyJumpTableEdge> edges) =>
        _hosts.BuildJumpTable(exitDestination, edges);
}
