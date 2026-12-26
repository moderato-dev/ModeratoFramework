using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.Units.AspNetCore;

/// <summary>The unit of the request. Order: tenant address, <see cref="UseModeratoUnitAddress"/>, static files,
/// authentication, tenant resolution, <see cref="UseModeratoUnitResolution"/>, <c>UseAuthorization()</c>.</summary>
public static class UnitApplicationBuilderExtensions
{
    /// <summary>Moves the units of the path to the path base, for pages and API alike, and starts routing after
    /// it.</summary>
    /// <param name="app">The application.</param>
    public static IApplicationBuilder UseModeratoUnitAddress(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var options = app.ApplicationServices.GetRequiredService<IOptions<UnitResolutionOptions>>().Value;
        return app.Use(next => UnitResolutionMiddleware.CreateForAddress(next, options)).UseRouting();
    }

    /// <summary>Puts the request in its unit, looked up in the tenant: 404 for an unknown unit, a redirect for a former
    /// slug, 400 when two answers differ. Whether the user may do something there is up to the permission of the
    /// endpoint, or of the use case.</summary>
    /// <param name="app">The application.</param>
    public static IApplicationBuilder UseModeratoUnitResolution(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.Use(UnitResolutionMiddleware.Create);
    }
}
