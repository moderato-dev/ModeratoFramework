namespace ModeratoApp.Host;

/// <summary>The host's own settings (section <c>Host</c>): which adapters run. The adapters' settings live in their own sections.</summary>
public static class HostSettings
{
    /// <summary><c>InProcess</c> (default) or <c>AzureServiceBus</c> (<c>Moderato:Messaging:AzureServiceBus</c>).</summary>
    public const string MessagingTransport = "Host:MessagingTransport";

    /// <summary><c>InMemory</c> (default) or <c>Hangfire</c> (connection string <see cref="JobsConnectionStringName"/>).</summary>
    public const string JobsAdapter = "Host:JobsAdapter";

    /// <summary>
    /// In-memory jobs only: <c>false</c> stops the background worker, so tests run due jobs themselves (<c>InMemoryJobs.AdvanceAsync</c>).
    /// <c>UseInMemory</c> options are code-only, unlike the relay's <c>Moderato:Messaging:Relay:IsEnabled</c>.
    /// </summary>
    public const string IsJobsWorkerEnabled = "Host:IsJobsWorkerEnabled";

    /// <summary>The audit module's database.</summary>
    public const string AuditConnectionStringName = "Audit";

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
    /// The modules whose changes are audited (<c>IModule.Name</c>); <c>dotnet new moderato-module</c> prints the entry to add, e.g.
    /// <c>CatalogNames.Module</c>. Empty: no audit module (it refuses to run without one).
    /// </summary>
    public static IReadOnlyList<string> AuditedModules { get; } = [];

    /// <summary>Whether the host has a module yet: <c>MapModules</c> and the audit module refuse to run without one.</summary>
    public static bool HasModules => AuditedModules.Count > 0;

    /// <summary>The cultures of the app: English (default) and Dutch.</summary>
    public static readonly string[] Cultures = ["en", "nl"];
}
