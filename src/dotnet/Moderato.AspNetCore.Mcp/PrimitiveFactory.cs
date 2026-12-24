using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace Moderato.AspNetCore.Mcp;

// Makes the SDK's own tools and resources, as its WithTools<T>() does.
internal sealed class PrimitiveFactory(
    IServiceProvider services
)
{
    public McpServerTool CreateTool(MethodInfo method)
    {
        var options = new McpServerToolCreateOptions { Services = services };
        var tool = method.IsStatic
            ? McpServerTool.Create(method, options: options)
            : McpServerTool.Create(method, request => TargetOf(method, request.Services), options);
        RequireAccess(tool, method);
        return tool;
    }

    public McpServerResource CreateResource(MethodInfo method)
    {
        var options = new McpServerResourceCreateOptions { Services = services };
        var resource = method.IsStatic
            ? McpServerResource.Create(method, options: options)
            : McpServerResource.Create(method, request => TargetOf(method, request.Services), options);
        RequireAccess(resource, method);
        return resource;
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
