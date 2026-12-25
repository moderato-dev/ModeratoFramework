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

    /// <summary>The notification preferences page, relative to <see cref="AppUrl"/>.</summary>
    public string NotificationPreferencesPath { get; set; } = "/account/notifications";

    /// <summary>Mails per minute per tenant and provider, counted in each app instance: with N instances the total
    /// is up to N times this; divide by the number of instances. 0 = no limit.</summary>
    public int MaxMailsPerMinute { get; set; }

    /// <summary>How often a failing mail is tried before it is listed as failed.</summary>
    public int MaxAttempts { get; set; } = 8;

    /// <summary>How long a failed mail stays in the list; the client app sets it.</summary>
    public TimeSpan FailedRetention { get; set; } = TimeSpan.FromDays(30);
}
