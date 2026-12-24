using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modularity;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Maps endpoints and modules: explicitly, no scanning.</summary>
public static class EndpointRouteBuilderExtensions
{
    private static readonly string[] QueryMethod = [HttpMethods.Query];

    /// <summary>Maps <typeparamref name="TEndpoint"/> on <paramref name="app"/>:
    /// <c>app.Map&lt;OpenAccountEndpoint&gt;()</c>.</summary>
    /// <typeparam name="TEndpoint">The endpoint.</typeparam>
    /// <param name="app">The route builder, usually the module's group.</param>
    /// <returns>The same builder, to map the next endpoint.</returns>
    public static IEndpointRouteBuilder Map<TEndpoint>(this IEndpointRouteBuilder app)
        where TEndpoint : IEndpoint
    {
        ArgumentNullException.ThrowIfNull(app);
        TEndpoint.Map(app);
        return app;
    }

    /// <summary>Maps an HTTP <c>QUERY</c> endpoint (RFC 10008: safe, idempotent, with a body), which is
    /// <c>MapMethods(pattern, [HttpMethods.Query], handler)</c>. A complex parameter binds from the JSON body, as for
    /// <c>POST</c>; OpenAPI 3.2 documents it as a <c>query</c> operation.</summary>
    public static RouteHandlerBuilder MapQuery(
        this IEndpointRouteBuilder app,
        [StringSyntax("Route")] string pattern,
        Delegate handler) =>
        app.MapMethods(pattern, QueryMethod, handler);

    /// <summary>Mounts every installed module that implements <see cref="IModuleWithEndpoints"/>, each in its own
    /// group: prefix <see cref="ModuleRoutes.Prefix"/> (<c>/api/customer-care</c>), its tag,
    /// <see cref="ModuleEndpointMetadata"/> and the paging defaults. Two modules on the same or a nested prefix throw
    /// an <see cref="InvalidOperationException"/>.</summary>
    public static IEndpointRouteBuilder MapModules(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (app.ServiceProvider.GetService<IModuleRegistry>() is not { } registry)
            return app;

        var configuration = app.ServiceProvider.GetService<IConfiguration>();
        var mounts = registry.Modules.OfType<IModuleWithEndpoints>()
            .Select(withEndpoints => (Module: (IModule)withEndpoints, Endpoints: withEndpoints))
            .Select(mount => (mount.Module, mount.Endpoints, Prefix: ModuleRoutes.Prefix(mount.Module, configuration)))
            .ToList();
        for (var i = 0; i < mounts.Count; i++)
        {
            for (var j = i + 1; j < mounts.Count; j++)
            {
                var (first, second) = (mounts[i], mounts[j]);
                if (ModuleRoutes.IsAtOrUnder(first.Prefix, second.Prefix) || ModuleRoutes.IsAtOrUnder(
                    second.Prefix,
                    first.Prefix))
                {
                    throw new InvalidOperationException(
                        $"Modules '{first.Module.Name}' ('{first.Prefix}') and '{second.Module.Name}' "
                        + $"('{second.Prefix}') share a route prefix: give one its own with "
                        + $"{ModuleRoutes.ConfigurationKey(first.Module.Name)} or "
                            + $"{ModuleRoutes.ConfigurationKey(second.Module.Name)}.");
                }
            }
        }

        foreach (var (module, endpoints, prefix) in mounts)
        {
            var group = app.MapGroup(prefix)
                .WithTags(ModuleNames.ToPascalCase(module.Name))
                .WithMetadata(new ModuleEndpointMetadata(module.Name))
                .WithPageDefaults();
            endpoints.MapEndpoints(group);
        }

        return app;
    }
}
