using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing;
using Moderato.Localization;
using Moderato.ServiceDefaults;

namespace Moderato.Hosting;

/// <summary>
/// The web host in three parts (ADR-0051): <see cref="AddModeratoDefaults"/>, one line per capability
/// (<c>AddModeratoMultiTenancy()</c>, <c>AddModeratoBff()</c> or <see cref="AddModeratoBearer"/>,
/// <see cref="ModeratoFrontendExtensions.AddModeratoFrontend"/>), then <see cref="UseModerato"/>. The eject (the calls
/// <see cref="UseModerato"/> makes, in order) is on the package page, section "What UseModerato does".
/// </summary>
public static class ModeratoHostingExtensions
{
    /// <summary>
    /// Registers what every web host has: the service defaults (telemetry, health, limits, container validation),
    /// auditing, localization and the request cultures, Problem Details, endpoints (incl. <c>AddAuthorization</c>),
    /// ETags, idempotency, the OpenAPI conventions and the current user. The host still calls
    /// <c>builder.Services.AddOpenApi("v1")</c> itself: ASP.NET Core's XML comment generator only intercepts that call
    /// in the host project.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="cultures">The app's cultures; the first is the base language (default culture and last
    /// fallback).</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddModeratoDefaults(
        this IHostApplicationBuilder builder,
        IReadOnlyList<string> cultures)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(cultures);
        if (cultures.Count == 0)
            throw new ArgumentException("Name at least one culture: the first is the base language.", nameof(cultures));

        string[] supported = [.. cultures];
        builder.AddModeratoServiceDefaults();
        var services = builder.Services;
        services.AddModeratoAuditing();
        services.AddModeratoLocalization(localization => localization.BaseLanguage = supported[0]);
        services.Configure<RequestLocalizationOptions>(localization => localization
            .SetDefaultCulture(supported[0])
            .AddSupportedCultures(supported)
            .AddSupportedUICultures(supported));
        services.AddModeratoProblemDetails();
        services.AddModeratoEndpoints();
        services.AddModeratoETags();
        services.AddModeratoIdempotency();
        services.AddModeratoOpenApi();
        services.AddModeratoCurrentUser();
        return builder;
    }

    /// <summary>
    /// Bearer tokens only (<c>Authentication:Schemes:Bearer</c>), e.g. for a frontend hosted elsewhere: ASP.NET Core's
    /// JWT bearer handler as the default scheme. The other choice is the cookie BFF (<c>AddModeratoBff()</c>,
    /// <c>Moderato.AspNetCore.Bff</c>).
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddModeratoBearer(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        return builder;
    }

    /// <summary>
    /// Builds the pipeline in its order for what the host registered: tenant resolution after
    /// <c>AddModeratoMultiTenancy()</c>, the built web app after
    /// <see cref="ModeratoFrontendExtensions.AddModeratoFrontend"/>, the sign-in package's middleware and endpoints
    /// (<see cref="ISignInPipeline"/>), then the modules, OpenAPI and health endpoints.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <param name="beforeAuthentication">
    /// Middleware between Problem Details (and the built web app) and authentication.
    /// </param>
    /// <returns>The same app.</returns>
    public static WebApplication UseModerato(
        this WebApplication app,
        Action<WebApplication>? beforeAuthentication = null)
    {
        ArgumentNullException.ThrowIfNull(app);

        var signIn = app.Services.GetService<ISignInPipeline>();
        var hasFrontend = ModeratoFrontendExtensions.IsRegistered(app.Services);
        var isMultiTenant = app.Services
            .GetRequiredService<IServiceProviderIsService>()
            .IsService(typeof(ITenantResolver));

        app.UseModeratoServiceDefaults();
        app.UseRequestLocalization();
        app.UseModeratoProblemDetails();
        if (hasFrontend)
            app.UseModeratoFrontend();
        beforeAuthentication?.Invoke(app);
        app.UseAuthentication();
        signIn?.UseAfterAuthentication(app);
        app.UseModeratoCurrentUser();
        if (isMultiTenant)
            app.UseModeratoTenantResolution();
        app.UseAuthorization();
        app.UseModeratoIdempotency();

        (signIn?.MapEndpoints(app) ?? app).MapModules();
        app.MapModeratoOpenApi();
        app.MapModeratoHealthEndpoints();
        return app;
    }
}
