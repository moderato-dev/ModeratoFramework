using Microsoft.AspNetCore.Routing;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// A module (<c>IModule</c>) that has HTTP endpoints. <see cref="EndpointRouteBuilderExtensions.MapModules"/> calls
/// <see cref="MapEndpoints"/> with the module's route group (<c>/banking</c>, tag <c>Banking</c>).
/// </summary>
public interface IModuleWithEndpoints
{
    /// <summary>
    /// Maps the module's endpoints: <c>app.Map&lt;OpenAccountEndpoint&gt;().Map&lt;GetAccountEndpoint&gt;()</c>.
    /// </summary>
    /// <param name="app">The module's route group.</param>
    void MapEndpoints(IEndpointRouteBuilder app);
}
