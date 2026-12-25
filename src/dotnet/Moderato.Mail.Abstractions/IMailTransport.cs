namespace Moderato.Mail.Abstractions;

/// <summary>The port every mail provider implements (SMTP, Azure Communication Services, your own).</summary>
public interface IMailTransport
{
    /// <summary>The provider name (<c>smtp</c>, <c>azure</c>), also the key of the throttling.</summary>
    string Provider { get; }

    /// <summary>Whether the provider only catches mails for a developer to read (Mailpit) and never delivers them. A
    /// catcher needs no recipient protection outside production.</summary>
    bool IsDevCatcher => false;

    /// <summary>Sends one mail. An exception means: not sent, try again later.</summary>
    /// <param name="mail">The mail.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>A task that completes when the provider accepted the mail.</returns>
    Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken);
}

/// <summary>A finished mail for a provider.</summary>
/// <param name="From">The From address.</param>
/// <param name="To">The To address.</param>
/// <param name="Subject">The subject.</param>
/// <param name="Text">The plain text version.</param>
public sealed record OutgoingMail(
    string From,
    string To,
    string Subject,
    string Text
)
{
    /// <summary>The From name.</summary>
    public string? FromName { get; init; }

    /// <summary>The To name.</summary>
    public string? ToName { get; init; }

    /// <summary>The Reply-To address.</summary>
    public string? ReplyTo { get; init; }

    /// <summary>The Reply-To name.</summary>
    public string? ReplyToName { get; init; }

    /// <summary>The HTML version, if any.</summary>
    public string? Html { get; init; }
}
