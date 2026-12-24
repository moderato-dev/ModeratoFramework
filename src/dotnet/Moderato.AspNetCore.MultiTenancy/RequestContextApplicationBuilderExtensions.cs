using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Context;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>
/// The request's user and tenant. Order: <c>UseAuthentication()</c>, <see cref="UseModeratoCurrentUser"/>,
/// <see cref="UseModeratoTenantResolution"/>, <c>UseAuthorization()</c>, <c>UseModeratoIdempotency()</c>, endpoints.
/// </summary>
public static class RequestContextApplicationBuilderExtensions
{
    /// <summary>
    /// Sets <see cref="ICurrentUser"/> of the request from the signed-in principal (<see cref="CurrentUserOptions"/>)
    /// and <see cref="ICurrentOrigin"/> from the caller (<see cref="WorkOriginOptions"/>).
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application, for chaining.</returns>
    public static IApplicationBuilder UseModeratoCurrentUser(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var options = app.ApplicationServices.GetRequiredService<IOptions<CurrentUserOptions>>().Value;
        var origins = app.ApplicationServices.GetRequiredService<IOptions<WorkOriginOptions>>().Value;
        var ownApplication = origins.Application
            ?? app.ApplicationServices.GetRequiredService<IHostEnvironment>().ApplicationName;
        return app.Use(next => CurrentUserMiddleware.Create(next, options, origins, ownApplication));
    }

    /// <summary>Resolves the tenant of each request (<see cref="ITenantResolver"/>) into its tenant context. Signed in
    /// without a tenant: 403; unknown tenant: 403/404; anonymous: host scope. Endpoints with
    /// <c>SkipTenantResolution()</c> are left alone.</summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application, for chaining.</returns>
    public static IApplicationBuilder UseModeratoTenantResolution(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var options = app.ApplicationServices.GetRequiredService<IOptions<TenantResolutionOptions>>().Value;
        return app.Use(next => TenantResolutionMiddleware.Create(next, options));
    }
}
