using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Idempotency;

/// <summary>Adds the idempotency middleware.</summary>
public static class IdempotencyApplicationBuilderExtensions
{
    /// <summary>
    /// Handles <c>Idempotency-Key</c> for endpoints with
    /// <see cref="IdempotencyEndpointConventionBuilderExtensions.RequireIdempotencyKey"/>. Order: after authentication,
    /// the request's user and tenant, and authorization (only authorized requests claim keys); directly before the
    /// endpoints.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application, for chaining.</returns>
    public static IApplicationBuilder UseModeratoIdempotency(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var services = app.ApplicationServices;
        var options = services.GetRequiredService<IOptions<IdempotencyOptions>>();
        var time = services.GetRequiredService<TimeProvider>();
        var logger = services.GetRequiredService<ILogger<IdempotencyMiddleware>>();
        return app.Use(next => new IdempotencyMiddleware(next, options, time, logger).InvokeAsync);
    }
}
