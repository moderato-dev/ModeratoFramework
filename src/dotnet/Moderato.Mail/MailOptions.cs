using System.Collections.ObjectModel;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

/// <summary>The settings of the mail of an app, section <c>Moderato:Mail</c>.</summary>
public sealed class MailOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Mail";

    /// <summary>The app name in the context variables.</summary>
    public string AppName { get; set; } = "";

    /// <summary>The base URL of the app, for the links.</summary>
    public Uri? AppUrl { get; set; }

    /// <summary>The language when nothing else says one.</summary>
    public string DefaultLanguage { get; set; } = "en";

    /// <summary>The time zone when the recipient has none.</summary>
    public string DefaultTimeZone { get; set; } = "UTC";

    /// <summary>The one sender of the app (ML-07); required.</summary>
    public SenderProfile? System { get; set; }

    /// <summary>Named senders (support, billing), each with own From and Reply-To.</summary>
    public Dictionary<string, SenderProfile> Profiles { get; } = new(StringComparer.Ordinal);

    /// <summary>The sign-in page, relative to <see cref="AppUrl"/>.</summary>
    public string SignInPath { get; set; } = "/sign-in";

    /// <summary>The account page, relative to <see cref="AppUrl"/>.</summary>
    public string AccountPath { get; set; } = "/account";

    /// <summary>The notification preferences page, relative to <see cref="AppUrl"/>; <see langword="null"/> = the app
    /// has none, and no mail links to it.</summary>
    public string? NotificationPreferencesPath { get; set; }

    /// <summary>The one-click unsubscribe endpoint (<c>MapMailUnsubscribe</c>), relative to the app URL.</summary>
    public string UnsubscribePath { get; set; } = "/mail/unsubscribe";

    /// <summary>What one click on the unsubscribe button switches off; the client app chooses.</summary>
    public MailUnsubscribeScope UnsubscribeScope { get; set; } = MailUnsubscribeScope.ThisType;

    /// <summary>Mails per minute per tenant and provider, counted in each app instance: with N instances the total
    /// is up to N times this; divide by the number of instances. 0 = no limit.</summary>
    public int MaxMailsPerMinute { get; set; }

    /// <summary>How often a failing mail is tried before it is listed as failed.</summary>
    public int MaxAttempts { get; set; } = 8;

    /// <summary>How long a failed mail stays in the list; the client app sets it.</summary>
    public TimeSpan FailedRetention { get; set; } = TimeSpan.FromDays(30);

    /// <summary>Which recipients get a mail outside production when the provider delivers for real.</summary>
    public MailProtection Protection { get; } = new();
}

/// <summary>Recipient protection for acceptance (ADR-0070): listed addresses and domains get the mail, all others
/// go to <see cref="TestMailbox"/> with the original recipient in the subject. Outside production a real provider
/// does not start until <see cref="TestMailbox"/> is set or <see cref="IsSendingToEveryone"/> is chosen.</summary>
public sealed class MailProtection
{
    /// <summary>Addresses that get the mail normally.</summary>
    public Collection<string> AllowedAddresses { get; } = [];

    /// <summary>Domains (<c>example.com</c>) whose addresses get the mail normally.</summary>
    public Collection<string> AllowedDomains { get; } = [];

    /// <summary>The one mailbox that gets every other mail; <see langword="null"/> = no protection.</summary>
    public string? TestMailbox { get; set; }

    /// <summary>Outside production: explicitly choose to send to every recipient, without protection.</summary>
    public bool IsSendingToEveryone { get; set; }

    internal bool IsOn => !string.IsNullOrWhiteSpace(TestMailbox);

    internal bool Allows(string address)
    {
        foreach (var allowed in AllowedAddresses)
        {
            if (string.Equals(allowed, address, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        var at = address.LastIndexOf('@', StringComparison.Ordinal);
        if (at < 0)
            return false;

        var domain = address[(at + 1)..];
        foreach (var allowed in AllowedDomains)
        {
            if (string.Equals(allowed, domain, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
