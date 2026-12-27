namespace Moderato.Modules.Mail.Infrastructure.Database;

/// <summary>The mail module's tables in schema <c>mail</c>; the app's Migrator creates them
/// (<c>Moderato.Modules.Mail.Migrations</c>).</summary>
public static class MailTables
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "mail";

    /// <summary>The mails that failed after all attempts.</summary>
    public const string FailedMailsTableName = "FailedMails";
}
