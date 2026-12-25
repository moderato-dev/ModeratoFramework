namespace Moderato.Modules.Mail;

/// <summary>The permissions of the mail module.</summary>
public static class MailPermissions
{
    /// <summary>See the failed mails (type, time, error; never the content), send them again or delete them.</summary>
    public const string ManageFailed = "mail.failed.manage";
}
