namespace Moderato.Mail.Abstractions;

/// <summary>The variables every mail can use (ML-17), filled in when the mail is sent.</summary>
/// <param name="App">The app.</param>
/// <param name="Tenant">The tenant the mail was queued in; <see langword="null"/> in the host scope.</param>
/// <param name="Recipient">The recipient.</param>
/// <param name="Links">Links into the app.</param>
/// <param name="SendDate">When the mail is sent.</param>
/// <param name="Sender">The resolved sender.</param>
public sealed record MailContext(
    MailApp App,
    MailTenant? Tenant,
    MailRecipientContext Recipient,
    MailLinks Links,
    DateTimeOffset SendDate,
    MailSenderContext Sender
)
{
    /// <summary>The tenant the mail was queued in, also when the app gives no <see cref="Tenant"/> details.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>Whether it is a transactional mail or a notification of the mail type.</summary>
    public MailKind Kind { get; init; }
}

/// <summary>The app: name and base URL.</summary>
/// <param name="Name">The name.</param>
/// <param name="Url">The base URL.</param>
public sealed record MailApp(string Name, Uri Url);

/// <summary>The tenant: name, slug and branding values (logo, colours) of the app.</summary>
/// <param name="Id">The tenant ID.</param>
/// <param name="Name">The name.</param>
/// <param name="Slug">The slug.</param>
public sealed record MailTenant(Guid Id, string Name, string Slug)
{
    /// <summary>The branding values.</summary>
    public IReadOnlyDictionary<string, string> Branding { get; init; } = new Dictionary<string, string>();
}

/// <summary>The recipient as the mail sees it.</summary>
/// <param name="DisplayName">The name; the address when unknown.</param>
/// <param name="Language">The resolved language.</param>
/// <param name="TimeZone">The time zone (IANA).</param>
public sealed record MailRecipientContext(string DisplayName, string Language, string TimeZone);

/// <summary>Links into the app, in the tenant of the mail.</summary>
/// <param name="Home">The start of the app, ending in <c>/</c>: the base of any other link.</param>
/// <param name="SignIn">The sign-in page.</param>
/// <param name="Account">The account page.</param>
/// <param name="NotificationPreferences">The notification preferences page; <see langword="null"/> when the app has
/// none.</param>
public sealed record MailLinks(
    Uri Home,
    Uri SignIn,
    Uri Account,
    Uri? NotificationPreferences
);

/// <summary>The sender as the mail sees it.</summary>
/// <param name="Profile">The profile name.</param>
/// <param name="DisplayName">The From name.</param>
/// <param name="Address">The From address.</param>
public sealed record MailSenderContext(string Profile, string? DisplayName, string Address);
