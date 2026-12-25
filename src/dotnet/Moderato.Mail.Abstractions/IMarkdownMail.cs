namespace Moderato.Mail.Abstractions;

/// <summary>A mail type whose text is Markdown with Fluid placeholders, never HTML (ML-23). The templates package
/// turns it into HTML inside the master layout and into the plain text version from the same Markdown.</summary>
public interface IMarkdownMail : IMailTemplate
{
    /// <summary>The text of the mail in <paramref name="language"/>.</summary>
    /// <param name="language">The resolved language of the mail.</param>
    /// <returns>The subject and the body, both with placeholders.</returns>
    MarkdownMailText Text(string language);

    /// <inheritdoc />
    MailContent IMailTemplate.Render(MailContext context) => throw new InvalidOperationException(
        $"{GetType().Name} is a Markdown mail: add the templates package (AddModeratoMailTemplates) to write it.");
}

/// <summary>The text of a Markdown mail.</summary>
/// <param name="Subject">The subject, one line, with Fluid placeholders.</param>
/// <param name="Body">The Markdown body with Fluid placeholders.</param>
public sealed record MarkdownMailText(string Subject, string Body);
