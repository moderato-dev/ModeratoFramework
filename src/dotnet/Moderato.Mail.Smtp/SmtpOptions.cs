using MailKit.Security;

namespace Moderato.Mail.Smtp;

/// <summary>The settings of the SMTP provider, section <c>Moderato:Mail:Smtp</c>.</summary>
public sealed class SmtpOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Mail:Smtp";

    /// <summary>The SMTP server; required.</summary>
    public string Host { get; set; } = "";

    /// <summary>The port; 0 = the default of <see cref="Security"/> (25, 465 or 587).</summary>
    public int Port { get; set; }

    /// <summary>How the connection is secured; the default upgrades to TLS when the server offers it.</summary>
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTlsWhenAvailable;

    /// <summary>The user name; <see langword="null"/> = no sign-in.</summary>
    public string? UserName { get; set; }

    /// <summary>The password; keep it in a secret store.</summary>
    public string? Password { get; set; }

    /// <summary>The server only catches mail for a developer to read (Mailpit), see
    /// <see cref="Moderato.Mail.Abstractions.IMailTransport.IsDevCatcher"/>.</summary>
    public bool IsDevCatcher { get; set; }
}
