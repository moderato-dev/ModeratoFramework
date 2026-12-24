using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.Mcp;

// Makes the SDK's own tools and resources, as its WithTools<T>() does, and fills in what the method already says: the
// schema of its answer and what its permission does.
internal sealed class PrimitiveFactory(
    IServiceProvider services,
    McpJson json,
    IOptions<PermissionOptions> permissions
)
{
    public McpServerTool CreateTool(MethodInfo method)
    {
        var options = new McpServerToolCreateOptions
        {
            Services = services,
            SerializerOptions = json.Options,
            SchemaCreateOptions = json.Schema,
        };
        var tool = method.IsStatic
            ? McpServerTool.Create(method, options: options)
            : McpServerTool.Create(method, request => TargetOf(method, request.Services), options);
        RequireAccess(tool, method);
        if (ToolAnswer.TypeOf(method) is { } answer)
        {
            ToolAnswer.RequirePaging(method, answer);
            if (method.GetCustomAttribute<McpServerToolAttribute>()?.OutputSchemaType is null)
                tool.ProtocolTool.OutputSchema = json.SchemaOf(answer);
        }

        Annotate(tool);
        return tool;
    }

    public McpServerResource CreateResource(MethodInfo method)
    {
        var options = new McpServerResourceCreateOptions
        {
            Services = services,
            SerializerOptions = json.Options,
            SchemaCreateOptions = json.Schema,
        };
        var resource = method.IsStatic
            ? McpServerResource.Create(method, options: options)
            : McpServerResource.Create(method, request => TargetOf(method, request.Services), options);
        RequireAccess(resource, method);
        return resource;
    }

    // What the attribute of the tool says itself goes first.
    private void Annotate(McpServerTool tool)
    {
        var effects = tool.Metadata.OfType<IAuthorizeData>()
            .Where(data => !string.IsNullOrWhiteSpace(data.Policy))
            .Select(data => permissions.Value.EffectOf(data.Policy!))
            .ToList();
        if (effects.Count == 0 || effects.Contains(null))
            return;

        var effect = effects.Max();
        var annotations = tool.ProtocolTool.Annotations ??= new ToolAnnotations();
        annotations.ReadOnlyHint ??= effect == PermissionEffect.Reads;
        annotations.DestructiveHint ??= effect == PermissionEffect.Destroys;
    }

    private static object TargetOf(MethodInfo method, IServiceProvider? services) =>
        ActivatorUtilities.CreateInstance(services!, method.ReflectedType!);

    private static void RequireAccess(IMcpServerPrimitive primitive, MethodInfo method)
    {
        if (!primitive.Metadata.Any(metadata => metadata
            is IAuthorizeData or IAuthorizationRequirementData or AuthorizationPolicy or IAllowAnonymous))
        {
            throw new InvalidOperationException(
                $"{method.ReflectedType?.Name}.{method.Name} does not say who may use it: add "
                + "[Authorize(Policy = <permission>)], or [AllowAnonymous] for everyone who may use the endpoint.");
        }
    }
}
