using Microsoft.Extensions.FileProviders;

namespace ModeratoApp.Host;

/// <summary>
/// Serves the built web app (<c>src/web/dist</c>) from the host: the files, then <c>index.html</c> for every GET or
/// HEAD outside <c>/api</c> and the host's own paths that matched no endpoint (a client-side route). Those paths and
/// missing built files keep their 404.
/// </summary>
public static class FrontendHosting
{
    /// <summary>
    /// The API (every module is mounted under <c>/api</c>, ADR-0044), the built files and the host's own paths: never
    /// the app.
    /// </summary>
    private static readonly string[] NotTheApp = [
        "/api",
        "/assets",
        "/bff",
        "/health",
        "/openapi",
        "/scalar",
        "/.well-known"
    ];

    /// <summary>
    /// The folder with the built <c>index.html</c>: <see cref="WebHostOptions.FrontendPath"/>, else <c>wwwroot</c> (a
    /// publish puts the build there), else the web app's <c>dist</c> next to the host (<c>dotnet run</c> after <c>pnpm
    /// build</c>).
    /// </summary>
    /// <param name="options">The host's settings.</param>
    /// <param name="environment">The host environment.</param>
    /// <returns>The folder, or <see langword="null"/> when no build is there.</returns>
    public static string? Locate(WebHostOptions options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);
        var configured = options.FrontendPath;
        string[] candidates = string.IsNullOrWhiteSpace(configured)
            ? [
                Path.Combine(environment.ContentRootPath, "wwwroot"),
                Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", "web", "dist"))
            ]
            : [Path.GetFullPath(configured, environment.ContentRootPath)];
        return candidates.FirstOrDefault(folder => File.Exists(Path.Combine(folder, "index.html")));
    }

    /// <summary>
    /// Files of <paramref name="folder"/> (hashed assets are cached for good), then <c>index.html</c> for a GET or HEAD
    /// that matched no endpoint and is outside <c>/api</c>, <c>/assets</c> and the host's paths. Put it after the
    /// problem middleware, before authentication. An unknown API path, a missing built file (a stale hashed asset after
    /// a deploy) and a wrong method (405) are not touched.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <param name="folder">The folder with the build.</param>
    /// <returns>The same app.</returns>
    public static WebApplication UseFrontend(this WebApplication app, string folder)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(folder),
            OnPrepareResponse = context =>
            {
                if (context.Context.Request.Path.StartsWithSegments("/assets", StringComparison.Ordinal))
                    context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            },
        });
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

    private static bool IsClientSideRoute(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && !NotTheApp.Any(path => request.Path.StartsWithSegments(path, StringComparison.OrdinalIgnoreCase));
}
