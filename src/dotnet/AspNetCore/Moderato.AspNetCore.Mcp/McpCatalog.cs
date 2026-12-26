using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;

namespace Moderato.AspNetCore.Mcp;

/// <summary>Reads what the mapped MCP endpoints offer, for contract tests and tooling.</summary>
public static class McpCatalog
{
    /// <summary>Every tool of one endpoint by name, whatever the permissions of a caller.</summary>
    /// <param name="services">The services of the started app.</param>
    /// <param name="endpoint">Its address as in <c>MapModeratoMcp("/mcp", …)</c>.</param>
    /// <exception cref="InvalidOperationException">The app maps no such endpoint.</exception>
    public static IReadOnlyList<Tool> ToolsOf(IServiceProvider services, string endpoint)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        var all = services.GetService<McpEndpoints>()?.All ?? [];
        var chosen = all.Where(candidate => candidate.Pattern == endpoint).ToList();
        if (chosen.Count == 0)
        {
            throw new InvalidOperationException(
                $"The app has no MCP endpoint '{endpoint}', only: "
                + $"{string.Join(", ", all.Select(candidate => candidate.Pattern).DefaultIfEmpty("none"))}.");
        }

        return
        [
            .. chosen.SelectMany(candidate => candidate.Modules.Keys)
                .Select(tool => tool.ProtocolTool)
                .OrderBy(tool => tool.Name, StringComparer.Ordinal),
        ];
    }
}
