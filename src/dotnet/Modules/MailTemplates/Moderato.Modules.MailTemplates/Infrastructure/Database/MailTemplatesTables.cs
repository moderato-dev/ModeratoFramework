namespace Moderato.Modules.MailTemplates.Infrastructure.Database;

/// <summary>The tables of the mail template module in schema <c>mailTemplates</c>; the app's Migrator creates them
/// (<c>Moderato.Modules.MailTemplates.Migrations</c>).</summary>
public static class MailTemplatesTables
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "mailTemplates";

    /// <summary>Every version of every changed text.</summary>
    public const string MailTextVersionsTableName = "MailTextVersions";
}
