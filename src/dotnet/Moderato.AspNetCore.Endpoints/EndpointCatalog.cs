using System.Reflection;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Reads the mapped endpoints from their metadata, for convention tests (paged lists) and tooling.</summary>
public static class EndpointCatalog
{
    /// <summary>
    /// Describes every route endpoint with an HTTP method, except those excluded from the API description (OpenAPI
    /// document, Scalar UI). Call it on a built app: <c>EndpointCatalog.Describe(factory.Services)</c>.
    /// </summary>
    /// <param name="services">The app's services (the <see cref="EndpointDataSource"/>).</param>
    /// <returns>The endpoints, one entry per HTTP method.</returns>
    public static IReadOnlyList<EndpointInfo> Describe(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return [.. services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(
                endpoint =>
                    endpoint.Metadata.GetMetadata<IExcludeFromDescriptionMetadata>()?.ExcludeFromDescription != true)
            .SelectMany(Describe)];
    }

    private static IEnumerable<EndpointInfo> Describe(RouteEndpoint endpoint)
    {
        var route = "/" + (endpoint.RoutePattern.RawText ?? string.Empty).TrimStart('/');
        var name = endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName ?? endpoint.DisplayName
            ?? route;
        var responseType = endpoint.Metadata.OfType<IProducesResponseTypeMetadata>()
            .Where(
                produces => produces.StatusCode is >= 200 and < 300 && produces.Type is { } type
                    && type != typeof(void))
            .OrderBy(produces => produces.StatusCode)
            .Select(produces => produces.Type)
            .FirstOrDefault();
        var isList = endpoint.Metadata.OfType<MethodInfo>().FirstOrDefault() is { } method && PageDefaults.IsPaged(
            method);
        var module = endpoint.Metadata.GetMetadata<ModuleEndpointMetadata>()?.ModuleName;

        return (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
            .Select(httpMethod => new EndpointInfo(name, httpMethod, route, responseType, isList, module));
    }
}
