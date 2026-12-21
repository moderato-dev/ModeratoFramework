using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Modularity;
using Moderato.Modules.Audit;

namespace ModeratoApp.Worker;

/// <summary>
/// The modules this worker host runs and the adapters of their messages and jobs (ADR-0044): Azure Service Bus and
/// Hangfire, the adapters that cross processes; this host receives and processes, the web host
/// (<c>Host:BackgroundWork</c> = <c>Worker</c>) only sends and enqueues.
/// </summary>
public static class AppModules
{
    // The web host's HostSettings names: the same databases.
    private const string AuditConnectionStringName = "Audit";
    private const string JobsConnectionStringName = "Jobs";

    /// <summary>Adds the messaging transport, the job adapter and the modules.</summary>
    /// <param name="builder">The host builder.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder)
    {
        builder.AddModeratoMessaging(messaging => messaging.UseAzureServiceBus());
        builder.AddModeratoJobs(jobs => jobs.UseHangfire(JobsConnectionStringName));

        // Every module this project references (src/*/*.Module), generated at compile time: AppModules.g.cs. A subset:
        // replace the call with the generated lines and delete the ones this host does not run (the convention tests
        // check every subscription and job still has a host).
        builder.AddReferencedModules();

        // The audit module records the changes of the modules; it refuses to run without one.
        string[] audited = [.. builder.GetModuleRegistry().Modules.Select(module => module.Name)];
        if (audited.Length > 0)
            builder.AddAuditModule(audit => audit
                .AuditedModules(audited)
                .UseSqlServerConnectionString(AuditConnectionStringName));

        return builder;
    }
}
