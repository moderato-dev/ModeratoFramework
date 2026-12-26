using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>What a sign-in package adds to the pipeline that <c>UseModerato()</c> (<c>Moderato.Hosting</c>) builds:
/// middleware right after <c>UseAuthentication()</c>, its own endpoints and the conventions of the module endpoints.
/// One per host, registered by its <c>Add*</c> call (the cookie BFF: <c>AddModeratoBff()</c>); a host without one
/// mounts the modules on the app.</summary>
public interface ISignInPipeline
{
    /// <summary>Adds the middleware that runs right after <c>UseAuthentication()</c>.</summary>
    /// <param name="app">The app.</param>
    void UseAfterAuthentication(IApplicationBuilder app);

    /// <summary>Adds the middleware that runs right after <c>UseAuthorization()</c>.</summary>
    /// <param name="app">The app.</param>
    void UseAfterAuthorization(IApplicationBuilder app)
    {
    }

    /// <summary>
    /// Maps the sign-in endpoints and returns the builder the modules are mounted on (<c>MapModules()</c>).
    /// </summary>
    /// <param name="app">The app.</param>
    /// <returns>The app, or a group with the conventions every module endpoint gets.</returns>
    IEndpointRouteBuilder MapEndpoints(IEndpointRouteBuilder app);
}
