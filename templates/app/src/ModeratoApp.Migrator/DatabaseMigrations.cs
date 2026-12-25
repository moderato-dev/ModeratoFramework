using Moderato.Migrations;

namespace ModeratoApp.Migrator;

// Public: the integration tests migrate their database with the same steps.
public static class DatabaseMigrations
{
    public static void Configure(MigratorBuilder migrator) => migrator
        .AddReferencedModules()
        .AddAudit()
#if (signIn)
        .AddBffSessions()
#endif
#if (authLocal && singleTenant)
        .AddIdentity(hasUsersPerTenant: false)
        .AddFirstAdmin("admin", hasUsersPerTenant: false)
#elseif (authLocal)
        .AddIdentity(hasUsersPerTenant: true)
#if (tenantDb)
        .AddFirstAdmin("platform", hasUsersPerTenant: true)
#else
        .AddFirstAdmin("admin", hasUsersPerTenant: true)
#endif
#elseif (appUsers)
        .AddIdentity(hasUsersPerTenant: true)
#endif
#if (aiClients)
        .AddAuthorizationServer()
#endif
#if (tenantDb)
        .AddTenants()
#endif
#if (hangfire)
        .AddHangfire()
#endif
        ;
}
