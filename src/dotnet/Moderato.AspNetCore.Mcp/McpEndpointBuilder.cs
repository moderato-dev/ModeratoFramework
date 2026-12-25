using ModelContextProtocol.Server;
using Moderato.Modularity;

namespace Moderato.AspNetCore.Mcp;

/// <summary>What one MCP endpoint offers: the host's choice, from what the modules name in
/// <see cref="IModuleWithMcp"/>.</summary>
public sealed class McpEndpointBuilder
{
    private readonly PrimitiveFactory _factory;
    private readonly IReadOnlyList<IModule> _modules;
    private readonly McpServerPrimitiveCollection<McpServerTool> _tools = [];
    private readonly McpServerResourceCollection _resources = [];
    private readonly Dictionary<McpServerTool, string> _modulesOfTools = [];
    private bool _hasAllModules;

    internal McpEndpointBuilder(PrimitiveFactory factory, IReadOnlyList<IModule> modules) =>
        (_factory, _modules) = (factory, modules);

    /// <summary>Everything of every installed module, also of modules added later: so a new app without tools
    /// starts, with a warning.</summary>
    public McpEndpointBuilder AddModules()
    {
        _hasAllModules = true;
        foreach (var module in _modules.Where(module => module is IModuleWithMcp))
            Add(module, []);

        return this;
    }

    /// <summary>The tools and resources of one module.</summary>
    /// <typeparam name="TModule">An installed module.</typeparam>
    /// <param name="names">Only the tools and resources with these names; none: all of the module.</param>
    /// <exception cref="InvalidOperationException">The module is not installed, or has none of that name.</exception>
    public McpEndpointBuilder AddModule<TModule>(params IReadOnlyCollection<string> names)
        where TModule : IModule, IModuleWithMcp
    {
        ArgumentNullException.ThrowIfNull(names);
        Add(
            _modules.FirstOrDefault(module => module is TModule) ?? throw new InvalidOperationException(
                $"{typeof(TModule).Name} is not installed: add builder.AddModule<{typeof(TModule).Name}>()."),
            names);
        return this;
    }

    internal McpEndpoint Build(string pattern) =>
        _tools.IsEmpty && _resources.IsEmpty && !_hasAllModules
            ? throw new InvalidOperationException(
                $"The MCP endpoint '{pattern}' offers nothing: choose modules with AddModules() or AddModule<T>().")
            : new McpEndpoint(pattern, _tools, _resources, _modulesOfTools);

    private void Add(IModule module, IReadOnlyCollection<string> names)
    {
        var offered = new McpModuleBuilder(_factory);
        ((IModuleWithMcp)module).AddMcp(offered);
        var known = offered.Tools.Select(tool => tool.ProtocolTool.Name)
            .Concat(offered.Resources.Select(NameOf))
            .ToList();
        if (names.FirstOrDefault(name => !known.Contains(name, StringComparer.Ordinal)) is { } unknown)
        {
            throw new InvalidOperationException(
                $"Module '{module.Name}' has no tool or resource '{unknown}', only: {string.Join(", ", known)}.");
        }

        foreach (var tool in offered.Tools.Where(tool => IsChosen(tool.ProtocolTool.Name, names)))
        {
            if (!_tools.TryAdd(tool))
                throw Twice(module, tool.ProtocolTool.Name);

            _modulesOfTools.Add(tool, module.Name);
        }

        foreach (var resource in offered.Resources.Where(resource => IsChosen(NameOf(resource), names)))
        {
            if (!_resources.TryAdd(resource))
                throw Twice(module, resource.ProtocolResourceTemplate.UriTemplate);
        }
    }

    private static string NameOf(McpServerResource resource) => resource.ProtocolResourceTemplate.Name;

    private static bool IsChosen(string name, IReadOnlyCollection<string> names) =>
        names.Count == 0 || names.Contains(name, StringComparer.Ordinal);

    private static InvalidOperationException Twice(IModule module, string name) =>
        new($"'{name}' of module '{module.Name}' is already on this MCP endpoint: rename it "
            + "([McpServerTool(Name = \"…\")]) or choose the module once.");
}
