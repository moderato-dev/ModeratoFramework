using Moderato.Modules.Platform.Migrations;

namespace Moderato.Migrations;

/// <summary>Adds the platform module's migrations to the app's Migrator.</summary>
public static class PlatformMigratorBuilderExtensions
{
    /// <summary>The connection string the step reads, else <c>Default</c>.</summary>
    public const string ConnectionStringName = "Platform";

    /// <summary>Adds <see cref="PlatformMigrations"/> as a step.</summary>
    public static MigratorBuilder AddPlatform(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, PlatformMigrations.MigrateUp);
    }
}
