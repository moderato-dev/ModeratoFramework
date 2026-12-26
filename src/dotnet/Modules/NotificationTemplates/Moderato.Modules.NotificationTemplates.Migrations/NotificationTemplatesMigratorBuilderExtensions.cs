using Moderato.Modules.NotificationTemplates.Migrations;

namespace Moderato.Migrations;

/// <summary>Adds the notification template module to the app's Migrator.</summary>
public static class NotificationTemplatesMigratorBuilderExtensions
{
    /// <summary>The default connection string name.</summary>
    public const string ConnectionStringName = "NotificationTemplates";

    /// <summary>Migrates the module in the database of <paramref name="connectionStringName"/>.</summary>
    /// <param name="migrator">The Migrator.</param>
    /// <param name="connectionStringName">The connection string name.</param>
    public static MigratorBuilder AddNotificationTemplates(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, NotificationTemplatesMigrations.MigrateUp);
    }
}
