using System.Diagnostics.CodeAnalysis;

namespace Moderato.Mail.Abstractions;

/// <summary>Queues mails in the unit of work of one module: the mail is stored with the business change in the same
/// <c>SaveChanges</c> (outbox), or not at all. Resolve it keyed by module name
/// (<c>[FromKeyedServices("banking")] IMail mail</c>).</summary>
[SuppressMessage("Naming", "CA1716", Justification = "To reads as the sentence; the framework targets C# only.")]
public interface IMail
{
    /// <summary>Starts a mail to <paramref name="recipient"/>.</summary>
    /// <param name="recipient">The recipient.</param>
    /// <returns>The builder; finish it with <see cref="MailBuilder.Queue"/>.</returns>
    MailBuilder To(MailRecipient recipient);
}

/// <summary>Stages a <see cref="QueuedMail"/>; implemented by the messaging adapter. Application code uses
/// <see cref="IMail"/>.</summary>
public interface IMailStager
{
    /// <summary>Stages the mail in the caller's unit of work.</summary>
    /// <param name="mail">The mail.</param>
    /// <param name="kind">Transactional mails are audited.</param>
    /// <param name="templateType">The mail type, which must be registered.</param>
    void Stage(QueuedMail mail, MailKind kind, Type templateType);
}
