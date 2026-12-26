using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.OpenApi;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing;
using Moderato.Idempotency.AspNetCore;
using Moderato.Localization;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.ServiceDefaults;
using Moderato.Units.AspNetCore;

namespace Moderato.Hosting;

/// <summary>The web host in three parts (ADR-0051): <see cref="AddModeratoDefaults"/>, one line per capability
/// (<c>AddModeratoRateLimits(...)</c>, <c>AddModeratoMultiTenancy(...)</c>, <c>AddModeratoBff()</c> or
/// <see cref="AddModeratoBearer"/>,
/// <see cref="ModeratoFrontendExtensions.AddModeratoFrontend"/>), then <see cref="UseModerato"/>. The eject (the calls
/// <see cref="UseModerato"/> makes, in order) is on the package page, section "What UseModerato does".</summary>
public static class ModeratoHostingExtensions
{
    /// <summary>Registers what every web host has: service defaults, auditing, localization, Problem Details,
    /// endpoints, ETags, idempotency, OpenAPI and the current user. The first of <paramref name="cultures"/> is the
    /// base language. The host adds the documents after its modules (<c>AddModeratoOpenApiDocuments</c>).</summary>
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

    /// <summary>Bearer tokens only (<c>Authentication:Schemes:Bearer</c>), e.g. for a frontend hosted elsewhere:
    /// ASP.NET Core's JWT bearer handler as the default scheme. The other choice is the cookie BFF
    /// (<c>AddModeratoBff()</c>, <c>Moderato.AspNetCore.Bff</c>).</summary>
    /// <param name="builder">The host builder.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddModeratoBearer(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        return builder;
    }

    /// <summary>Builds the pipeline in its order for what the host registered: tenant and unit resolution, the built
    /// web app, sign-in, modules, OpenAPI and health endpoints. <paramref name="beforeAuthentication"/> adds middleware
    /// between Problem Details and authentication.</summary>
    public static WebApplication UseModerato(
        this WebApplication app,
        Action<WebApplication>? beforeAuthentication = null)
    {
        ArgumentNullException.ThrowIfNull(app);

        var signIn = app.Services.GetService<ISignInPipeline>();
        var hasFrontend = ModeratoFrontendExtensions.IsRegistered(app.Services);
        var isMultiTenant = app.Services
            .GetRequiredService<IServiceProviderIsService>()
            .IsService(typeof(TenantSelection));
        var hasUnits = app.Services
            .GetRequiredService<IServiceProviderIsService>()
            .IsService(typeof(UnitLinks));

        app.UseModeratoServiceDefaults();
        app.UseRequestLocalization();
        app.UseModeratoProblemDetails();
        if (isMultiTenant)
            app.UseModeratoTenantAddress();
        if (hasUnits)
            app.UseModeratoUnitAddress();
        if (hasFrontend)
            app.UseModeratoFrontend();
        beforeAuthentication?.Invoke(app);
        app.UseAuthentication();
        signIn?.UseAfterAuthentication(app);
        app.UseModeratoCurrentUser();
        if (isMultiTenant)
            app.UseModeratoTenantResolution();
        app.UseModeratoRateLimits();
        if (hasUnits)
            app.UseModeratoUnitResolution();
        app.UseAuthorization();
        signIn?.UseAfterAuthorization(app);
        app.UseModeratoIdempotency();

        (signIn?.MapEndpoints(app) ?? app).MapModules();
        if (hasUnits)
            app.MapModeratoUnitBreadcrumb();
        app.MapModeratoOpenApi();
        app.MapModeratoHealthEndpoints();
        return app;
    }
}
