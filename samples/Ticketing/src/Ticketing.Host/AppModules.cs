using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.Modules.Audit;

namespace Ticketing.Host;

/// <summary>
/// The modules this host runs and the adapters of their messages and jobs (ADR-0044); <c>Program.cs</c> only calls
/// <see cref="AddAppModules"/>.
/// </summary>
public static class AppModules
{
    /// <summary>Adds the messaging transport, the job adapter and the modules.</summary>
    /// <param name="builder">The host builder.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder)
    {
        var configuration = builder.Configuration;

        // Messaging and jobs: the adapter is a deployment choice.
        builder.AddModeratoMessaging(messaging =>
        {
            if (string.Equals(configuration[HostSettings.MessagingTransport], "AzureServiceBus", StringComparison.OrdinalIgnoreCase))
                messaging.UseAzureServiceBus();
            else
                messaging.UseInProcess();
        });
        builder.AddModeratoJobs(jobs =>
        {
            if (string.Equals(configuration[HostSettings.JobsAdapter], "Hangfire", StringComparison.OrdinalIgnoreCase))
                jobs.UseHangfire(HostSettings.JobsConnectionStringName);
            else
                jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = configuration.GetValue(HostSettings.IsJobsWorkerEnabled, true));
        });

        // Every module this project references (src/*/*.Module), generated at compile time: AppModules.g.cs.
        builder.AddReferencedModules();

        // The audit module records the changes of the app's modules; it refuses to run without one.
        string[] audited = [.. builder.GetModuleRegistry().Modules.Select(module => module.Name)];
        if (audited.Length > 0)
            builder.AddAuditModule(audit => audit
                .AuditedModules(audited)
                .UseSqlServerConnectionString(HostSettings.AuditConnectionStringName));

        return builder;
    }
}
