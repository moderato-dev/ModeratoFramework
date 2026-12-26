using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Units.AspNetCore;

namespace Moderato.Hosting;

/// <summary>
/// The built web app on the host (ADR-0028, ADR-0054): <see cref="AddModeratoFrontend"/>, then <c>UseModerato()</c>
/// calls <see cref="UseModeratoFrontend"/>.
/// </summary>
public static class ModeratoFrontendExtensions
{
    /// <summary>
    /// The response header with the environment name; the shell reads it when <c>config.json</c> names none (a web app
    /// hosted apart).
    /// </summary>
    public const string EnvironmentHeaderName = "Moderato-Environment";

    private static readonly string[] NotTheApp =
        ["/api", "/assets", "/bff", "/health", "/openapi", "/scalar", "/connect/authorize", "/.well-known", "/account"];

    /// <summary>Registers <see cref="ModeratoFrontendOptions"/> (section <c>Moderato:Frontend</c>; the environment
    /// defaults to the host's), so <c>UseModerato()</c> serves the built web app, its <c>/config.json</c> and the
    /// <see cref="EnvironmentHeaderName"/> header.</summary>
    /// <param name="builder">The host builder.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddModeratoFrontend(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddOptions<ModeratoFrontendOptions>()
            .BindConfiguration(ModeratoFrontendOptions.Section)
            .PostConfigure<IHostEnvironment>((options, environment) =>
            {
                if (string.IsNullOrWhiteSpace(options.Environment))
                    options.Environment = environment.EnvironmentName;
            })
            .ValidateOnStart();
        builder.Services.AddSingleton<FrontendMarker>();
        return builder;
    }

    /// <summary>Adds <see cref="EnvironmentHeaderName"/> to every response and serves <c>/config.json</c> (always:
    /// the Vite dev server asks it too); with a build it also serves the built files and <c>index.html</c> for a GET or
    /// HEAD that matched no endpoint. <c>UseModerato()</c> calls it.</summary>
    /// <param name="app">The app.</param>
    public static WebApplication UseModeratoFrontend(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var options = app.Services.GetRequiredService<IOptions<ModeratoFrontendOptions>>().Value;
        var environment = options.Environment ?? app.Environment.EnvironmentName;
        app.Use((context, next) =>
        {
            context.Response.OnStarting(static state =>
            {
                var (response, name) = ((HttpResponse, string))state;
                response.Headers.TryAdd(EnvironmentHeaderName, name);
                return Task.CompletedTask;
            }, (context.Response, environment));
            return next(context);
        });

        var folder = Locate(options.Path, app.Environment);
        var config = folder is null ? null : Path.Combine(folder, "config.json");
        var environmentJson = EnvironmentJson(options, environment);
        var tenantPath = app.Services.GetRequiredService<IOptions<TenantResolutionOptions>>().Value.PathFormat;
        var unitPaths = app.Services.GetRequiredService<IOptions<UnitResolutionOptions>>().Value.PathFormats;
        app.MapGet("/config.json", async (HttpContext context) =>
        {
            var json = config is not null && File.Exists(config)
                ? JsonNode.Parse(await File.ReadAllTextAsync(config, context.RequestAborted))?.AsObject() ?? []
                : [];
            json["environment"] = environmentJson.DeepClone();
            if (tenantPath is not null)
                json["tenantPath"] = tenantPath;
            if (unitPaths.Count > 0)
                json["unitPaths"] = new JsonArray([.. unitPaths.Select(format => JsonValue.Create(format))]);
            context.Response.Headers.CacheControl = "no-cache";
            return TypedResults.Text(json.ToJsonString(), "application/json");
        }).AllowAnonymous().SkipTenantResolution().DisableRateLimiting().ExcludeFromDescription();

        if (folder is null)
            return app;

        var accountPages = AccountPages.Of(folder);
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(folder),
            OnPrepareResponse = context =>
            {
                var path = context.Context.Request.Path;
                if (path.StartsWithSegments("/assets", StringComparison.Ordinal)
                    || path.StartsWithSegments("/account/assets", StringComparison.Ordinal))
                    context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                else if (path.StartsWithSegments("/account", StringComparison.OrdinalIgnoreCase))
                    accountPages?.Protect(context.Context.Response);
            },
        });
        accountPages?.Map(app);
        var index = Path.Combine(folder, "index.html");
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint() is not null || !IsClientSideRoute(context.Request))
            {
                await next(context);
                return;
            }

            context.Response.ContentType = "text/html";
            context.Response.Headers.CacheControl = "no-cache";
            await context.Response.SendFileAsync(index, context.RequestAborted);
        });
        return app;
    }

    internal static bool IsRegistered(IServiceProvider services) => services.GetService<FrontendMarker>() is not null;

    private static JsonObject EnvironmentJson(ModeratoFrontendOptions options, string name)
    {
        var json = new JsonObject { ["name"] = name };
        if (!string.IsNullOrWhiteSpace(options.EnvironmentLabel))
            json["label"] = options.EnvironmentLabel;
        if (options.EnvironmentTone is { } tone)
            json["tone"] = JsonNamingPolicy.CamelCase.ConvertName(tone.ToString());
        if (options.IsEnvironmentBannerShown is { } isShown)
            json["isBannerShown"] = isShown;
        return json;
    }

    private static string? Locate(string? configured, IHostEnvironment environment)
    {
        var root = environment.ContentRootPath;
        string[] candidates = string.IsNullOrWhiteSpace(configured)
            ? [Path.Combine(root, "wwwroot"), Path.GetFullPath(Path.Combine(root, "..", "web", "app", "dist"))]
            : [Path.GetFullPath(configured, root)];
        return candidates.FirstOrDefault(folder => File.Exists(Path.Combine(folder, "index.html")));
    }

    private static bool IsClientSideRoute(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && !NotTheApp.Any(path => request.Path.StartsWithSegments(path, StringComparison.OrdinalIgnoreCase));

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by the container.")]
    private sealed class FrontendMarker;
}
