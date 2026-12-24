#if (hangfire || serviceBus)
using Moderato.AspNetCore.OpenApi;
#endif
using Moderato.Jobs;
#if (hangfire)
using Moderato.Jobs.Hangfire;
#endif
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
#if (serviceBus)
using Moderato.Messaging.AzureServiceBus;
#endif
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.Modules.Audit;
#if (authLocal)
using Moderato.Modules.Identity;
#endif

namespace ModeratoApp.Host;

public static class AppModules
{
    private static readonly string BackgroundWorkKey = ConfigurationPath.Combine(
        WebHostOptions.Section,
        nameof(WebHostOptions.BackgroundWork));

    public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder)
    {
        var host = WebHostOptions.Read(builder.Configuration);
        var hasWorker = host.BackgroundWork == BackgroundWork.Worker;
#if (hangfire || serviceBus)
        // No cloud services in Development, Testing and the build-time OpenAPI run; a test that needs the production
        // adapters swaps them in its fixture (ReplaceModeratoJobsAdapter, ReplaceModeratoMessagingTransport).
        var isLocal = builder.Environment.IsDevelopment()
            || builder.Environment.IsEnvironment("Testing")
            || BuildTimeDocument.IsGenerating;
#endif
#if (hangfire && serviceBus)
        if (hasWorker && isLocal && !BuildTimeDocument.IsGenerating)
        {
            throw new InvalidOperationException(
                $"{BackgroundWorkKey} = {BackgroundWork.Worker} needs Azure Service Bus and Hangfire; "
                + $"{builder.Environment.EnvironmentName} runs the in-process adapters, which cannot cross processes.");
        }
#else
        if (hasWorker)
        {
            throw new InvalidOperationException(
                $"{BackgroundWorkKey} = {BackgroundWork.Worker} needs Azure Service Bus and Hangfire (dotnet new "
                + "moderato-app --worker): the in-process adapters cannot cross processes.");
        }
#endif

        // Messaging and jobs: the adapters are chosen here, in code; with a worker host this host only sends and
        // enqueues.
        builder.AddModeratoMessaging(messaging =>
        {
#if (serviceBus)
            if (isLocal)
                messaging.UseInProcess();
            else
                messaging.UseAzureServiceBus(serviceBus => serviceBus.IsReceivingEnabled = !hasWorker);
#else
            messaging.UseInProcess();
#endif
        });
        builder.AddModeratoJobs(jobs =>
        {
#if (hangfire)
            if (isLocal)
                jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = host.IsJobsWorkerEnabled);
            else
                jobs.UseHangfire(
                    HostSettings.JobsConnectionStringName,
                    hangfire => hangfire.IsServerEnabled = !hasWorker,
                    fallbackName: HostSettings.DefaultConnectionStringName);
#else
            jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = host.IsJobsWorkerEnabled);
#endif
        });

        // Generated: every referenced module (AppModules.g.cs). A subset: paste the generated lines and delete the ones
        // this host does not run (the convention tests check every subscription and job still has a host).
        builder.AddReferencedModules();

        // The audit module records the changes of the app's modules; it refuses to run without one.
#if (authLocal)
        // The identity module adds the sign-ins and other security events; it is a registered module only with
        // ManageRoles.
        string[] audited =
        [
            .. builder.GetModuleRegistry().Modules
                .Select(module => module.Name)
                .Union([IdentityModuleTables.Schema]),
        ];
#else
        string[] audited = [.. builder.GetModuleRegistry().Modules.Select(module => module.Name)];
#endif
        if (audited.Length > 0)
            builder.AddAuditModule(audit => audit
                .AuditedModules(audited)
                .UseSqlServerConnectionString(
                    HostSettings.AuditConnectionStringName,
                    fallbackName: HostSettings.DefaultConnectionStringName));

        return builder;
    }
}
