using Microsoft.AspNetCore.Routing;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// One use case's endpoint: a class that maps itself. The module lists its endpoints explicitly with
/// <see cref="EndpointRouteBuilderExtensions.Map{TEndpoint}"/>; nothing is scanned.
/// </summary>
public interface IEndpoint
{
    /// <summary>Maps the endpoint: route, handler, name, authorization, responses.</summary>
    /// <param name="app">The module's route group.</param>
    static abstract void Map(IEndpointRouteBuilder app);
}
