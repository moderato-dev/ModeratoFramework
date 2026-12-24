using Moderato.Modules.Tenants.Migrations;

namespace Moderato.Migrations;

/// <summary>Adds the tenant module's migrations to the app's Migrator.</summary>
public static class TenantsMigratorBuilderExtensions
{
    /// <summary>The connection string the step reads, else <c>Default</c>.</summary>
    public const string ConnectionStringName = "Tenants";

    /// <summary>Adds <see cref="TenantsMigrations"/> as a step.</summary>
    public static MigratorBuilder AddTenants(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, TenantsMigrations.MigrateUp);
    }
}
