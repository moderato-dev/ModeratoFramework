namespace Moderato.AspNetCore.Mcp;

/// <summary>A module (<c>IModule</c>) with tools or resources for AI clients. Naming them here gives nobody access: the
/// host chooses the endpoints they are on
/// (<see cref="McpEndpointRouteBuilderExtensions.MapModeratoMcp"/>).</summary>
public interface IModuleWithMcp
{
    /// <summary>Names the module's tools and resources:
    /// <c>mcp.AddTools&lt;AccountTools&gt;().AddResources&lt;AccountDocuments&gt;()</c>.</summary>
    /// <param name="mcp">The module's list.</param>
    void AddMcp(McpModuleBuilder mcp);
}
