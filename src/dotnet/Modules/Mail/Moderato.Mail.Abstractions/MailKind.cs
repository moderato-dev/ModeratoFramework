namespace Moderato.Mail.Abstractions;

/// <summary>What a mail is for: it decides whether queueing it is audited (ADR-0070).</summary>
public enum MailKind
{
    /// <summary>A mail the user needs for an action, such as a reset link: audited (who, template, recipient; no
    /// content).</summary>
    Transactional,

    /// <summary>A mail of a notification (ADR-0071): not audited.</summary>
    Notification,
}
