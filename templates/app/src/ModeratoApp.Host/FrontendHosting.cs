using ModeratoApp.Composition;
using Microsoft.Extensions.FileProviders;

namespace ModeratoApp.Host;

/// <summary>
/// Serves the built web app (<c>src/js/apps/web/dist</c>) from the host: the files, then <c>index.html</c> for a browser navigation that
/// matched no endpoint (a client-side route). The host's own paths and every other request keep their 404 problem.
/// </summary>
public static class FrontendHosting
{
    private static readonly string[] HostPaths = ["/bff", "/health", "/openapi", "/scalar"];

    /// <summary>
    /// The folder with the built <c>index.html</c>: <see cref="HostSettings.FrontendPath"/>, else <c>wwwroot</c> (a publish puts the
    /// build there), else the web app's <c>dist</c> next to the host (<c>dotnet run</c> after <c>pnpm build</c>).
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="environment">The host environment.</param>
    /// <returns>The folder, or <see langword="null"/> when no build is there.</returns>
    public static string? Locate(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        var configured = configuration[HostSettings.FrontendPath];
        string[] candidates = string.IsNullOrWhiteSpace(configured)
            ? [Path.Combine(environment.ContentRootPath, "wwwroot"), Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", "js", "apps", "web", "dist"))]
            : [Path.GetFullPath(configured, environment.ContentRootPath)];
        return candidates.FirstOrDefault(folder => File.Exists(Path.Combine(folder, "index.html")));
    }

    /// <summary>
    /// Files of <paramref name="folder"/> (hashed assets are cached for good), then <c>index.html</c> for a GET or HEAD that accepts
    /// <c>text/html</c>, matched no endpoint and is not one of the host's paths. Put it after the problem middleware, before authentication.
    /// An API call (it asks for JSON) to an unknown path, and a wrong method (405), are not touched.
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
            if (context.GetEndpoint() is not null || !IsNavigation(context.Request))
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

    private static bool IsNavigation(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && request.Headers.Accept.Any(accept => accept?.Contains("text/html", StringComparison.OrdinalIgnoreCase) == true)
        && !HostPaths.Any(path => request.Path.StartsWithSegments(path, StringComparison.OrdinalIgnoreCase));
}
