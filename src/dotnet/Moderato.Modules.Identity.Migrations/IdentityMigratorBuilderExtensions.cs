using Moderato.Modules.Identity.Migrations;

namespace Moderato.Migrations;

public static class IdentityMigratorBuilderExtensions
{
    public const string ConnectionStringName = "Identity";

    public static MigratorBuilder AddIdentity(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, IdentityMigrations.MigrateUp);
    }
}
