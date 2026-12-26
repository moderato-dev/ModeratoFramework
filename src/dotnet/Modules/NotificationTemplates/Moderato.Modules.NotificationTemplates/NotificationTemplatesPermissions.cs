namespace Moderato.Modules.NotificationTemplates;

/// <summary>The permissions of the notification template module.</summary>
public static class NotificationTemplatesPermissions
{
    /// <summary>Changes the texts of the platform, which every tenant without an own text uses; only for platform
    /// operators.</summary>
    public const string ManagePlatform = "notification-templates.texts.manage-platform";

    /// <summary>Changes the texts of the own tenant.</summary>
    public const string ManageTenant = "notification-templates.texts.manage-tenant";

    /// <summary>Every permission.</summary>
    public static IReadOnlyList<string> All { get; } = [ManagePlatform, ManageTenant];
}
