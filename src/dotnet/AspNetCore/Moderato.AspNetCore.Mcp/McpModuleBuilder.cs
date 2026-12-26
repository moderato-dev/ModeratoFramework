using System.Reflection;
using ModelContextProtocol.Server;

namespace Moderato.AspNetCore.Mcp;

/// <summary>The tools and resources of one module: classes with the attributes of the MCP SDK
/// (<c>[McpServerTool]</c>, <c>[McpServerResource]</c>), each method with its permission
/// (<c>[Authorize(Policy = …)]</c>). An instance is made per call, with its services.</summary>
public sealed class McpModuleBuilder
{
    private readonly PrimitiveFactory _factory;

    internal McpModuleBuilder(PrimitiveFactory factory) => _factory = factory;

    internal List<McpServerTool> Tools { get; } = [];

    internal List<McpServerResource> Resources { get; } = [];

    /// <summary>Adds the <c>[McpServerTool]</c> methods of <typeparamref name="TTools"/>.</summary>
    /// <typeparam name="TTools">A class with <c>[McpServerToolType]</c>.</typeparam>
    /// <exception cref="InvalidOperationException">It has none, or one does not say who may call it.</exception>
    public McpModuleBuilder AddTools<TTools>()
        where TTools : class
    {
        Tools.AddRange(MethodsOf<McpServerToolAttribute>(typeof(TTools)).Select(_factory.CreateTool));
        return this;
    }

    /// <summary>Adds the <c>[McpServerResource]</c> methods of <typeparamref name="TResources"/>.</summary>
    /// <typeparam name="TResources">A class with <c>[McpServerResourceType]</c>.</typeparam>
    /// <exception cref="InvalidOperationException">It has none, or one does not say who may read it.</exception>
    public McpModuleBuilder AddResources<TResources>()
        where TResources : class
    {
        Resources.AddRange(MethodsOf<McpServerResourceAttribute>(typeof(TResources)).Select(_factory.CreateResource));
        return this;
    }

    private static List<MethodInfo> MethodsOf<TAttribute>(Type type)
        where TAttribute : Attribute
    {
        const BindingFlags Any =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var methods = type.GetMethods(Any).Where(method => method.IsDefined(typeof(TAttribute))).ToList();
        if (methods.Count == 0)
        {
            throw new InvalidOperationException(
                $"{type.Name} has no method with [{typeof(TAttribute).Name[..^nameof(Attribute).Length]}].");
        }

        return methods;
    }
}
