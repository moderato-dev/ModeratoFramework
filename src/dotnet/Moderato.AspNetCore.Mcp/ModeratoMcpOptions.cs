namespace Moderato.AspNetCore.Mcp;

/// <summary>What the host chooses for MCP, in
/// <see cref="McpHostApplicationBuilderExtensions.AddModeratoMcp"/>.</summary>
public sealed class ModeratoMcpOptions
{
    private readonly HashSet<string> _withoutAudit = new(StringComparer.Ordinal);

    /// <summary>The key in the <c>_meta</c> of a call where a client says which AI model made it. The audit keeps what
    /// it says as <c>aiModel</c>; it proves nothing and gives no rights. Default the OpenTelemetry name
    /// <c>gen_ai.request.model</c>.</summary>
    public string AiModelMetaKey { get; set; } = "gen_ai.request.model";

    /// <summary>The calls to the tools of these modules are not audited. Without it a module with tools and no audit
    /// stops the start.</summary>
    /// <param name="modules">Their names (<c>IModule.Name</c>).</param>
    public ModeratoMcpOptions WithoutAudit(params IEnumerable<string> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        _withoutAudit.UnionWith(modules);
        return this;
    }

    internal bool IsAudited(string module) => !_withoutAudit.Contains(module);
}
