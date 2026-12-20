namespace ModeratoApp.Host;

/// <summary>
/// The web host's own settings (section <see cref="Section"/>), validated on start. The adapters are chosen in code
/// (<c>AppModules.cs</c>); their settings live in their own sections. The worker host (with <c>--worker</c>) always runs Azure
/// Service Bus and Hangfire.
/// </summary>
public sealed class WebHostOptions
{
    /// <summary>The configuration section.</summary>
    public const string Section = "Host";

    /// <summary>
    /// Folder with the built web app (<c>index.html</c>). Default: <c>wwwroot</c>, else <c>../js/apps/web/dist</c> (see <see cref="FrontendHosting"/>);
    /// no build there: the host serves the API only.
    /// </summary>
    public string? FrontendPath { get; set; }

    /// <summary>Where the web host's subscriptions and jobs run.</summary>
    public BackgroundWork BackgroundWork { get; set; }

    /// <summary>
    /// In-memory jobs only: <see langword="false"/> stops the background worker, so tests run due jobs themselves (<c>InMemoryJobs.AdvanceAsync</c>).
    /// <c>UseInMemory</c> options are code-only, unlike the relay's <c>IsEnabled</c>.
    /// </summary>
    public bool IsJobsWorkerEnabled { get; set; } = true;

    /// <summary>The settings while the host is built (the adapters are chosen before the container exists).</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The bound settings; an unknown value throws.</returns>
    public static WebHostOptions Read(IConfiguration configuration) =>
        configuration.GetSection(Section).Get<WebHostOptions>() ?? new();
}
