namespace Moderato.Modules.MailTemplates;

/// <summary>The permissions of the mail template module.</summary>
public static class MailTemplatesPermissions
{
    /// <summary>Changes the texts of the platform, which every tenant without an own text uses; only for platform
    /// operators.</summary>
    public const string ManagePlatform = "mail-templates.texts.manage-platform";

    /// <summary>Changes the texts of the own tenant.</summary>
    public const string ManageTenant = "mail-templates.texts.manage-tenant";

    /// <summary>Every permission.</summary>
    public static IReadOnlyList<string> All { get; } = [ManagePlatform, ManageTenant];
}
