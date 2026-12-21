using Moderato.Modules.Audit.Migrations;

namespace Moderato.Migrations;

public static class AuditMigratorBuilderExtensions
{
    public const string ConnectionStringName = "Audit";

    public static MigratorBuilder AddAudit(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, AuditMigrations.MigrateUp);
    }
}
