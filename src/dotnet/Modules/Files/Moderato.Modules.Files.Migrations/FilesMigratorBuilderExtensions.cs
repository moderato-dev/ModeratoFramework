using Moderato.Modules.Files.Migrations;

namespace Moderato.Migrations;

/// <summary>Adds the files module to the app's Migrator.</summary>
public static class FilesMigratorBuilderExtensions
{
    /// <summary>The default connection string name.</summary>
    public const string ConnectionStringName = "Files";

    /// <summary>Migrates the files module in the database of <paramref name="connectionStringName"/>.</summary>
    /// <param name="migrator">The Migrator.</param>
    /// <param name="connectionStringName">The connection string name.</param>
    public static MigratorBuilder AddFiles(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, FilesMigrations.MigrateUp);
    }
}
