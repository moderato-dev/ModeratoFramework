using Moderato.Modules.Identity.Migrations;

namespace Moderato.Migrations;

public static class IdentityMigratorBuilderExtensions
{
    public const string ConnectionStringName = "Identity";

    /// <summary>Adds the identity module's migrations.</summary>
    /// <param name="migrator">The app's Migrator.</param>
    /// <param name="hasUsersPerTenant">The same choice as the host's: <see langword="true"/> with
    /// <c>UseUsersPerTenant()</c>, <see langword="false"/> in an app without tenants.</param>
    /// <param name="connectionStringName">The identity database; missing: <c>Default</c>.</param>
    public static MigratorBuilder AddIdentity(
        this MigratorBuilder migrator,
        bool hasUsersPerTenant,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(
            connectionStringName,
            (connectionString, loggerFactory) => IdentityMigrations.MigrateUp(
                connectionString,
                hasUsersPerTenant,
                loggerFactory));
    }
}
