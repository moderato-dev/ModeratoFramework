using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Context;

namespace Moderato.MultiTenancy.AspNetCore;

/// <summary>
/// The request's user and tenant. Order: <see cref="UseModeratoTenantAddress"/>, <c>UseAuthentication()</c>,
/// <see cref="UseModeratoCurrentUser"/>, <see cref="UseModeratoTenantResolution"/>, <c>UseAuthorization()</c>,
/// <c>UseModeratoIdempotency()</c>, endpoints.
/// </summary>
public static class RequestContextApplicationBuilderExtensions
{
    /// <summary>Sets <see cref="ICurrentUser"/> of the request from the signed-in principal
    /// (<see cref="CurrentUserOptions"/>) and <see cref="ICurrentOrigin"/> from the caller
    /// (<see cref="WorkOriginOptions"/>).</summary>
    /// <param name="app">The application.</param>
    public static IApplicationBuilder UseModeratoCurrentUser(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var options = app.ApplicationServices.GetRequiredService<IOptions<CurrentUserOptions>>().Value;
        var origins = app.ApplicationServices.GetRequiredService<IOptions<WorkOriginOptions>>().Value;
        var ownApplication = origins.Application
            ?? app.ApplicationServices.GetRequiredService<IHostEnvironment>().ApplicationName;
        return app.Use(next => CurrentUserMiddleware.Create(next, options, origins, ownApplication));
    }

    /// <summary>Handles a URL that names its tenant, for pages and API alike: moves a tenant path to the path base,
    /// answers 404 for an unknown tenant and redirects a former slug. Starts routing after it, so call it before
    /// static files and authentication.</summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application, for chaining.</returns>
    public static IApplicationBuilder UseModeratoTenantAddress(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var options = app.ApplicationServices.GetRequiredService<IOptions<TenantResolutionOptions>>().Value;
        return app.Use(next => TenantResolutionMiddleware.CreateForAddress(next, options)).UseRouting();
    }

    /// <summary>Resolves the tenant of each request (<see cref="ITenantResolver"/>) into its tenant context: 404 for an
    /// unknown tenant or one the user does not belong to, 400 when two resolvers disagree, 403 for a signed-in request
    /// without one; anonymous: host scope. Endpoints with <c>SkipTenantResolution()</c> are left alone.</summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application, for chaining.</returns>
    public static IApplicationBuilder UseModeratoTenantResolution(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var options = app.ApplicationServices.GetRequiredService<IOptions<TenantResolutionOptions>>().Value;
        return app.Use(next => TenantResolutionMiddleware.Create(next, options));
    }
}
