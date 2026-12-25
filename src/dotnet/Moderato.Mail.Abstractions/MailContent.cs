namespace Moderato.Mail.Abstractions;

/// <summary>The rendered mail: a subject, the plain text and optionally HTML. The plain text is always written, also
/// when there is HTML.</summary>
public sealed record MailContent
{
    /// <summary>Creates the content.</summary>
    /// <param name="subject">The subject, one line.</param>
    /// <param name="text">The plain text version.</param>
    /// <param name="html">The HTML version; <see langword="null"/> for a plain mail.</param>
    /// <exception cref="ArgumentException">The subject or the plain text is empty.</exception>
    public MailContent(string subject, string text, string? html = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Subject = subject;
        Text = text;
        Html = html;
    }

    /// <summary>The subject.</summary>
    public string Subject { get; }

    /// <summary>The plain text version.</summary>
    public string Text { get; }

    /// <summary>The HTML version, if any.</summary>
    public string? Html { get; }
}
