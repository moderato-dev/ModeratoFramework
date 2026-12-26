namespace Moderato.Modules.NotificationTemplates.Domain;

/// <summary>Who may change the texts of a notification type; the app chooses per type. The text of a tenant wins over
/// that of
/// the platform, which wins over the original.</summary>
[Flags]
public enum TemplateTextEditors
{
    /// <summary>Nobody: always the original text.</summary>
    None = 0,

    /// <summary>The platform admin, for every tenant.</summary>
    PlatformAdmin = 1,

    /// <summary>The admins of a tenant, for that tenant.</summary>
    TenantAdmin = 2,

    /// <summary>Both.</summary>
    PlatformAndTenantAdmin = PlatformAdmin | TenantAdmin,
}
