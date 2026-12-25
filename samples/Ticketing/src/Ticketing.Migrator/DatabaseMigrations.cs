using Moderato.Migrations;

namespace Ticketing.Migrator;

// Public: the integration tests migrate their database with the same steps.
public static class DatabaseMigrations
{
    public static void Configure(MigratorBuilder migrator) => migrator
        .AddReferencedModules()
        .AddAudit()
        .AddSettings()
        .AddTenants()
        .AddIdentity(hasUsersPerTenant: true)
        .AddMail()
        .AddAuthorizationServer()
        .AddHangfire();
}
