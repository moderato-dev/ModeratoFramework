namespace Moderato.Modules.NotificationTemplates.Infrastructure.Database;

/// <summary>The tables of the notification template module in schema <c>notificationTemplates</c>; the app's Migrator
/// creates them
/// (<c>Moderato.Modules.NotificationTemplates.Migrations</c>).</summary>
public static class NotificationTemplatesTables
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "notificationTemplates";

    /// <summary>Every version of every changed text.</summary>
    public const string TemplateTextVersionsTableName = "TemplateTextVersions";
}
