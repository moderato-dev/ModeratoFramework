namespace ModeratoApp.Host.Seeding;

/// <summary>
/// <c>dotnet ModeratoApp.Host.dll seed</c>: demo data for a local run, after the Migrator (<c>dotnet run --project
/// src/ModeratoApp.Migrator</c>). Empty on purpose: fill it as the modules appear. Rules: seed code lives in the host
/// (modules do not know each other), goes through the modules' own use cases (handlers resolved in a tenant scope,
/// never SQL), is idempotent (a tenant that is already seeded is left alone), and relays the outbox at the end so
/// subscribers (other modules) catch up.
/// </summary>
public static class DemoData
{
    /// <summary>The command-line verb.</summary>
    public const string Command = "seed";

    /// <summary>Seeds every configured tenant that is not seeded yet.</summary>
    /// <param name="services">The built host's services (nothing needs to run: no relay, no job worker).</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>A task that completes when the data is in place.</returns>
    public static Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        return Task.CompletedTask;
    }
}
