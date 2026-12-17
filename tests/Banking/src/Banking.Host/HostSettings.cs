namespace Banking.Host;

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

    /// <summary>The cultures of the app: English (default) and Dutch.</summary>
    public static readonly string[] Cultures = ["en", "nl"];
}
