using Moderato.AspNetCore.OpenApi;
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

        // Adapters are chosen in code: Development, Testing and the build-time OpenAPI run go without cloud services; a test that
        // needs the production adapters replaces them in its fixture (ReplaceModeratoJobsAdapter, ReplaceModeratoMessagingTransport).
        var isLocal = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing") || BuildTimeDocument.IsGenerating;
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
                jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = configuration.GetValue(HostSettings.IsJobsWorkerEnabled, true));
            else
                jobs.UseHangfire(HostSettings.JobsConnectionStringName);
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
