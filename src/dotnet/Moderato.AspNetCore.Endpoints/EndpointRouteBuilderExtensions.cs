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

    /// <summary>
    /// Maps <typeparamref name="TEndpoint"/> on <paramref name="app"/>: <c>app.Map&lt;OpenAccountEndpoint&gt;()</c>.
    /// </summary>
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

    /// <summary>
    /// Maps an HTTP <c>QUERY</c> endpoint (RFC 10008: safe, idempotent, with a body), which is
    /// <c>MapMethods(pattern, [HttpMethods.Query], handler)</c>. A complex parameter binds from the
    /// JSON body, as for <c>POST</c>; OpenAPI 3.2 documents it as a <c>query</c> operation.
    /// </summary>
    /// <param name="app">The route builder.</param>
    /// <param name="pattern">The route pattern.</param>
    /// <param name="handler">The handler; its query parameter is the body.</param>
    /// <returns>The endpoint builder.</returns>
    public static RouteHandlerBuilder MapQuery(
        this IEndpointRouteBuilder app,
        [StringSyntax("Route")] string pattern,
        Delegate handler) =>
        app.MapMethods(pattern, QueryMethod, handler);

    /// <summary>
    /// Mounts every installed module (<c>builder.AddModule&lt;T&gt;()</c>) that implements
    /// <see cref="IModuleWithEndpoints"/>, in the order added, each in its own group: route prefix
    /// <see cref="ModuleRoutes.Prefix"/> (default <c>/api/{name in kebab-case}</c>, an <see cref="IFrameworkModule"/>
    /// <c>/api/moderato/{name}</c>, overridden by <c>Moderato:Modules:{name}:RoutePrefix</c>), tag = name in
    /// PascalCase, <see cref="ModuleEndpointMetadata"/>, and <see cref="PageDefaults.WithPageDefaults{TBuilder}"/>.
    /// <c>banking</c> → <c>/api/banking</c>, tag <c>Banking</c>; <c>customerCare</c> → <c>/api/customer-care</c>, tag
    /// <c>CustomerCare</c>.
    /// </summary>
    /// <param name="app">The app, or a group with conventions for all modules
    /// (<c>app.MapGroup("").RequireBffCsrfHeader().MapModules()</c>).</param>
    /// <returns>The same builder.</returns>
    /// <remarks>A host without modules yet (a freshly generated app) maps nothing. Two modules on the same or a nested
    /// prefix, or an app module in the framework modules' space, are an
    /// <see cref="InvalidOperationException"/>.</remarks>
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
