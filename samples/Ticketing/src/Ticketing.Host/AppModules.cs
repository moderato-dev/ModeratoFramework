using Moderato.AspNetCore.OpenApi;
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Jobs.InMemory;
using Moderato.Mail.Smtp;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.Modules.Audit;
using Moderato.Modules.Identity;
using Moderato.Modules.Mail;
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

        // The audit module records the changes of the modules, tenants and identity (Program.cs) included.
        string[] audited = [.. builder.GetModuleRegistry().Modules.Select(module => module.Name)];
        if (audited.Length > 0)
            builder.AddAuditModule(audit => audit
                .AuditedModules(audited)
                .UseSqlServerConnectionString(
                    HostSettings.AuditConnectionStringName,
                    fallbackName: HostSettings.DefaultConnectionStringName));

        // Invitations go by mail; in Development Mailpit catches them. After the audit: the mail module has no audit
        // records of its own.
        builder.AddMailModule(mail => mail
            .UsedBy(IdentityModule.ModuleName)
            .UseSqlServerConnectionString(
                HostSettings.MailConnectionStringName,
                fallbackName: HostSettings.DefaultConnectionStringName));
        builder.Services.AddModeratoMailSmtp(builder.Configuration);

        return builder;
    }
}
