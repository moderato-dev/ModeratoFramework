using Moderato.Modules.MailTemplates.Migrations;

namespace Moderato.Migrations;

/// <summary>Adds the mail template module to the app's Migrator.</summary>
public static class MailTemplatesMigratorBuilderExtensions
{
    /// <summary>The default connection string name.</summary>
    public const string ConnectionStringName = "MailTemplates";

    /// <summary>Migrates the module in the database of <paramref name="connectionStringName"/>.</summary>
    /// <param name="migrator">The Migrator.</param>
    /// <param name="connectionStringName">The connection string name.</param>
    public static MigratorBuilder AddMailTemplates(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, MailTemplatesMigrations.MigrateUp);
    }
}
