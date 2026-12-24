using Moderato.AspNetCore.OpenApi;
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.Modules.Audit;
using Moderato.Modules.Identity;
using Moderato.Modules.Settings;

namespace Ticketing.Host;

public static class AppModules
{
    public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder)
    {
        var host = WebHostOptions.Read(builder.Configuration);

        // No cloud services in Development, Testing and the build-time OpenAPI run; a test that needs the production
        // adapters swaps them in its fixture (ReplaceModeratoJobsAdapter, ReplaceModeratoMessagingTransport).
        var isLocal = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment(
            "Testing") || BuildTimeDocument.IsGenerating;
        builder.AddModeratoMessaging(messaging =>
        {
            if (isLocal)
                messaging.UseInProcess();
            else
                messaging.UseAzureServiceBus();
        });
        builder.AddModeratoJobs(jobs =>
        {
            if (isLocal)
                jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = host.IsJobsWorkerEnabled);
            else
                jobs.UseHangfire(
                    HostSettings.JobsConnectionStringName,
                    fallbackName: HostSettings.DefaultConnectionStringName);
        });

        // Every module this project references (src/*/*.Module), generated at compile time: AppModules.g.cs.
        builder.AddReferencedModules();

        // The values admins give to the modules' settings while the app runs.
        builder.AddSettingsModule(settings => settings.UseSqlServerConnectionString(
            HostSettings.SettingsConnectionStringName,
            fallbackName: HostSettings.DefaultConnectionStringName));

        // The audit module records the changes of the app's modules; it refuses to run without one.
        // The identity module is not an app module: it adds the sign-ins and other security events.
        string[] audited =
        [
            .. builder.GetModuleRegistry().Modules.Select(module => module.Name),
            IdentityModuleTables.Schema,
        ];
        if (audited.Length > 0)
            builder.AddAuditModule(audit => audit
                .AuditedModules(audited)
                .UseSqlServerConnectionString(
                    HostSettings.AuditConnectionStringName,
                    fallbackName: HostSettings.DefaultConnectionStringName));

        return builder;
    }
}
