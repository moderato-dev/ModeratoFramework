using System.Text.Json;

namespace ModeratoApp.Host;

/// <summary>
/// The settings of the web host (section <c>Host</c>): which adapters run and where the background work runs. The adapters'
/// settings live in their own sections. The worker host (with <c>--worker</c>) always runs Azure Service Bus and Hangfire.
/// </summary>
public static class HostSettings
{
#if (signIn)
    /// <summary>
    /// <c>Bff</c> (default): the frontend signs in through the cookie BFF on this host (<c>Moderato:Bff</c>), the session cookie
    /// authenticates the API. <c>JwtBearer</c>: bearer tokens only (<c>Authentication:Schemes:Bearer</c>), e.g. for a frontend
    /// hosted elsewhere.
    /// </summary>
    public const string Authentication = "Host:Authentication";

    /// <summary>Whether <see cref="Authentication"/> is the cookie BFF (anything but <c>JwtBearer</c>).</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns><see langword="true"/> for the BFF.</returns>
    public static bool IsBff(IConfiguration configuration) =>
        !string.Equals(configuration?[Authentication], "JwtBearer", StringComparison.OrdinalIgnoreCase);
#endif

    /// <summary>
    /// Folder with the built web app (<c>index.html</c>). Default: <c>wwwroot</c>, else <c>../js/apps/web/dist</c> (see the web host's <c>FrontendHosting</c>);
    /// no build there: the host serves the API only.
    /// </summary>
    public const string FrontendPath = "Host:FrontendPath";

    /// <summary><c>InProcess</c> (default) or <c>AzureServiceBus</c> (<c>Moderato:Messaging:AzureServiceBus</c>).</summary>
    public const string MessagingTransport = "Host:MessagingTransport";

    /// <summary><c>InMemory</c> (default) or <c>Hangfire</c> (connection string <see cref="JobsConnectionStringName"/>).</summary>
    public const string JobsAdapter = "Host:JobsAdapter";

    /// <summary>
    /// Where the web host's subscriptions and jobs run. <c>InProcess</c> (default): in the web host. <c>Worker</c>: in the worker host
    /// (<c>dotnet new moderato-app --worker</c>), which registers its own modules; the web host only sends and enqueues. Needs
    /// <see cref="MessagingTransport"/> <c>AzureServiceBus</c> and <see cref="JobsAdapter"/> <c>Hangfire</c>: the in-process adapters
    /// cannot cross processes.
    /// </summary>
    public const string BackgroundWork = "Host:BackgroundWork";

    /// <summary>Whether <see cref="MessagingTransport"/> is Azure Service Bus.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns><see langword="true"/> for <c>AzureServiceBus</c>.</returns>
    public static bool IsAzureServiceBus(IConfiguration configuration) =>
        string.Equals(configuration?[MessagingTransport], "AzureServiceBus", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether <see cref="JobsAdapter"/> is Hangfire.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns><see langword="true"/> for <c>Hangfire</c>.</returns>
    public static bool IsHangfire(IConfiguration configuration) =>
        string.Equals(configuration?[JobsAdapter], "Hangfire", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether <see cref="BackgroundWork"/> is <c>Worker</c>: the worker host runs the subscriptions and jobs.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns><see langword="true"/> for <c>Worker</c>.</returns>
    public static bool HasWorker(IConfiguration configuration) =>
        string.Equals(configuration?[BackgroundWork], "Worker", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// In-memory jobs only: <c>false</c> stops the background worker, so tests run due jobs themselves (<c>InMemoryJobs.AdvanceAsync</c>).
    /// <c>UseInMemory</c> options are code-only, unlike the relay's <c>Moderato:Messaging:Relay:IsEnabled</c>.
    /// </summary>
    public const string IsJobsWorkerEnabled = "Host:IsJobsWorkerEnabled";

    /// <summary>The audit module's database.</summary>
    public const string AuditConnectionStringName = "Audit";

    /// <summary>The identity module's database (local sign-in accounts, schema <c>identity</c>).</summary>
    public const string IdentityConnectionStringName = "Identity";

    /// <summary>Hangfire's database.</summary>
    public const string JobsConnectionStringName = "Jobs";

    /// <summary>The connection string every database falls back to when it has none of its own (one database for the whole app).</summary>
    public const string DefaultConnectionStringName = "Default";

    /// <summary>The connection string <paramref name="name"/>, else <see cref="DefaultConnectionStringName"/>.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="name">The database's connection string name.</param>
    /// <returns>The connection string.</returns>
    public static string ConnectionString(IConfiguration configuration, string name)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.GetConnectionString(name) ?? configuration.GetConnectionString(DefaultConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{name}' (or '{DefaultConnectionStringName}') is missing.");
    }

    /// <summary>
    /// The cultures of the app from <c>languages.json</c> (the app root, copied next to the assembly): the base language first
    /// (default culture and last fallback), then the extra languages. Add a language there, not here.
    /// </summary>
    public static readonly string[] Cultures = ReadCultures(Path.Combine(AppContext.BaseDirectory, "languages.json"));

    private static string[] ReadCultures(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        return [root.GetProperty("base").GetString()!, .. root.GetProperty("extra").EnumerateArray().Select(language => language.GetString()!)];
    }
}
