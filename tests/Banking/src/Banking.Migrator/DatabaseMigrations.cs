using Moderato.Migrations;

namespace Banking.Migrator;

// Public: the integration tests migrate their database with the same steps.
public static class DatabaseMigrations
{
    public static void Configure(MigratorBuilder migrator) => migrator
        .AddReferencedModules()
        .AddAudit()
        .AddHangfire();
}
