using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moderato.Auditing;
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Messaging.InProcess;
using Moderato.Modules.Audit;
using Moderato.MultiTenancy;
using Moderato.ServiceDefaults;

namespace ModeratoApp.Composition;

/// <summary>The kind of host that runs the app's modules.</summary>
public enum HostKind
{
    /// <summary>The web host (<c>ModeratoApp.Host</c>): the HTTP edge; also the background work unless <see cref="HostSettings.BackgroundWork"/> is <c>Worker</c>.</summary>
    Web,

    /// <summary>The worker host (<c>ModeratoApp.Worker</c>): subscriptions and jobs, no HTTP.</summary>
    Worker,
}

/// <summary>
/// What every host of the app runs, in one place: platform, messaging, jobs and the modules. The web host adds its HTTP edge, the
/// worker host nothing: both install the same modules, so a module's subscriptions and jobs run wherever the background work runs.
/// </summary>
public static class AppComposition
{
    /// <summary>Adds the platform, the messaging transport, the job adapter and the modules.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="kind">The host that is built.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddAppComposition(this IHostApplicationBuilder builder, HostKind kind)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuration = builder.Configuration;
        var hasWorker = kind == HostKind.Worker || HostSettings.HasWorker(configuration);
        if (hasWorker && !(HostSettings.IsAzureServiceBus(configuration) && HostSettings.IsHangfire(configuration)))
        {
            throw new InvalidOperationException(
                $"A worker host needs {HostSettings.MessagingTransport} = AzureServiceBus and {HostSettings.JobsAdapter} = Hangfire: the in-process adapters cannot cross processes.");
        }

        var runsBackgroundWork = kind == HostKind.Worker || !hasWorker;

        // Platform: telemetry, health, limits, container validation; context, tenants from configuration, auditing.
        builder.AddModeratoServiceDefaults();
        builder.Services.AddModeratoMultiTenancy(configuration);
        builder.Services.AddModeratoAuditing();

        // Messaging and jobs: the adapter is a deployment choice; with a worker host the web host only sends and enqueues.
        builder.AddModeratoMessaging(messaging =>
        {
            if (HostSettings.IsAzureServiceBus(configuration))
                messaging.UseAzureServiceBus(serviceBus => serviceBus.IsReceivingEnabled = runsBackgroundWork);
            else
                messaging.UseInProcess();
        });
        builder.AddModeratoJobs(jobs =>
        {
            if (HostSettings.IsHangfire(configuration))
                jobs.UseHangfire(HostSettings.JobsConnectionStringName, hangfire => hangfire.IsServerEnabled = runsBackgroundWork);
            else
                jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = configuration.GetValue(HostSettings.IsJobsWorkerEnabled, true));
        });

        // Modules: `dotnet new moderato-module` prints the lines to add here (plus `using Moderato.Modularity;` and the module namespace).
        // The audit module needs at least one audited module, so it joins the app with the first module (HostSettings.AuditedModules).
        if (HostSettings.HasModules)
            builder.AddAuditModule(audit => audit
                .AuditedModules(HostSettings.AuditedModules)
                .UseSqlServerConnectionString(HostSettings.AuditConnectionStringName));

        return builder;
    }
}
