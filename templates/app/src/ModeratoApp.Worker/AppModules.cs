using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Modularity;
using Moderato.Modules.Audit;
#if (tenantDb)
using Moderato.Modules.Tenants;
#endif

namespace ModeratoApp.Worker;

public static class AppModules
{
    // The web host's HostSettings names: the same databases.
    private const string AuditConnectionStringName = "Audit";
    private const string DefaultConnectionStringName = "Default";
    private const string JobsConnectionStringName = "Jobs";
#if (tenantDb)
    private const string TenantsConnectionStringName = "Tenants";
#endif
#if (authLocal || appUsers)
    private const string IdentityModuleName = "identity";
#endif

    public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder)
    {
        builder.AddModeratoMessaging(messaging => messaging.UseAzureServiceBus());
        builder.AddModeratoJobs(jobs => jobs.UseHangfire(
            JobsConnectionStringName,
            fallbackName: DefaultConnectionStringName));

        // Generated: every referenced module (AppModules.g.cs). A subset: paste the generated lines and delete the ones
        // this host does not run (the convention tests check every subscription and job still has a host).
        builder.AddReferencedModules();
#if (tenantDb)

        // The tenants of the web host: the jobs and messages of a suspended one wait here.
        builder.AddTenantsModule(tenants => tenants
            .UseSqlServerConnectionString(TenantsConnectionStringName, fallbackName: DefaultConnectionStringName)
            .CreatedByPlatformAdmins()
            .ReserveOldSlugs());
#endif

        // The audit module records the changes of the modules; it refuses to run without one.
#if (authLocal || appUsers)
        // The identity module is not an app module: it adds the sign-ins and other security events.
        string[] audited =
        [
            .. builder.GetModuleRegistry().Modules.Select(module => module.Name),
            IdentityModuleName,
        ];
#else
        string[] audited = [.. builder.GetModuleRegistry().Modules.Select(module => module.Name)];
#endif
        if (audited.Length > 0)
            builder.AddAuditModule(audit => audit
                .AuditedModules(audited)
                .UseSqlServerConnectionString(
                    AuditConnectionStringName,
                    fallbackName: DefaultConnectionStringName));

        return builder;
    }
}
