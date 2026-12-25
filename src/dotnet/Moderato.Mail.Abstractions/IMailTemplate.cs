namespace Moderato.Mail.Abstractions;

/// <summary>A mail type in code: the model of the mail and its text. Implement <see cref="IMailTemplate{TSelf}"/> on
/// a record; the record holds the data of one mail, which is stored encrypted until it is sent.</summary>
public interface IMailTemplate
{
    /// <summary>Forces a language (<c>nl</c>); <see langword="null"/> = the language of the recipient.</summary>
    string? Language => null;

    /// <summary>Writes the mail from the model and the context, in <see cref="MailContext.Recipient"/>'s
    /// language.</summary>
    /// <param name="context">The context variables.</param>
    /// <returns>The mail.</returns>
    MailContent Render(MailContext context);
}

/// <summary>The static part of a mail type: its name, description and limits.</summary>
/// <typeparam name="TSelf">The mail type itself.</typeparam>
public interface IMailTemplate<TSelf> : IMailTemplate
    where TSelf : IMailTemplate<TSelf>
{
    /// <summary>The stable name <c>&lt;module&gt;.&lt;kebab-name&gt;</c> (<c>identity.reset-password</c>): stored with
    /// every waiting mail, so never rename it while mails can wait.</summary>
    static abstract string Name { get; }

    /// <summary>When the mail is sent, or its goal; shown to the admins who edit it.</summary>
    static abstract string Description { get; }

    /// <summary>Latest send time after queueing (password reset: 1 hour); later mails are dropped and logged.
    /// <see langword="null"/> = none.</summary>
    static virtual TimeSpan? LatestSendTime => null;

    /// <summary>Whether it is a transactional mail or a notification.</summary>
    static virtual MailKind Kind => MailKind.Transactional;

    /// <summary>The model for previews and test mails; <see langword="null"/> = made from the types of the model.
    /// Give one when the constructor refuses some values.</summary>
    static virtual TSelf? Sample => default;

    /// <summary>A notification the user cannot switch off: it gets no one-click unsubscribe (ML-18).</summary>
    static virtual bool IsRequired => false;
}
