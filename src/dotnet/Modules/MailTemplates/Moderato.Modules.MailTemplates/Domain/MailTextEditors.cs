namespace Moderato.Modules.MailTemplates.Domain;

/// <summary>Who may change the text of a mail; the app chooses per mail type. The text of a tenant wins over that of
/// the platform, which wins over the original.</summary>
[Flags]
public enum MailTextEditors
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
