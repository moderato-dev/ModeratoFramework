using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.Modules.Audit;

namespace ModeratoApp.Host;

/// <summary>
/// The modules this host runs and the adapters of their messages and jobs (ADR-0044). Each host has its own <c>AppModules.cs</c>;
/// <c>Program.cs</c> only calls <see cref="AddAppModules"/>.
/// </summary>
public static class AppModules
{
    /// <summary>Adds the messaging transport, the job adapter and the modules.</summary>
    /// <param name="builder">The host builder.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        var hasWorker = HostSettings.HasWorker(configuration);
        if (hasWorker && !(HostSettings.IsAzureServiceBus(configuration) && HostSettings.IsHangfire(configuration)))
        {
            throw new InvalidOperationException(
                $"A worker host needs {HostSettings.MessagingTransport} = AzureServiceBus and {HostSettings.JobsAdapter} = Hangfire: the in-process adapters cannot cross processes.");
        }

        // Messaging and jobs: the adapter is a deployment choice; with a worker host this host only sends and enqueues.
        builder.AddModeratoMessaging(messaging =>
        {
            if (HostSettings.IsAzureServiceBus(configuration))
                messaging.UseAzureServiceBus(serviceBus => serviceBus.IsReceivingEnabled = !hasWorker);
            else
                messaging.UseInProcess();
        });
        builder.AddModeratoJobs(jobs =>
        {
            if (HostSettings.IsHangfire(configuration))
                jobs.UseHangfire(HostSettings.JobsConnectionStringName, hangfire => hangfire.IsServerEnabled = !hasWorker);
            else
                jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = configuration.GetValue(HostSettings.IsJobsWorkerEnabled, true));
        });

        // Every module this project references (src/*/*.Module), generated at compile time: AppModules.g.cs. A subset: replace the
        // call with the generated lines and delete the ones this host does not run (the convention tests check every subscription
        // and job still has a host).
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
