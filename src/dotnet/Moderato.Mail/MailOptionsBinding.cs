using System.Globalization;
using Microsoft.Extensions.Configuration;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

// Bound by hand: Microsoft.Extensions.Configuration.Binder is not part of the base framework.
internal static class MailOptionsBinding
{
    public static void Bind(IConfigurationSection section, MailOptions options)
    {
        options.AppName = section["AppName"] ?? options.AppName;
        options.AppUrl = Uri.TryCreate(section["AppUrl"], UriKind.Absolute, out var url) ? url : options.AppUrl;
        options.DefaultLanguage = section["DefaultLanguage"] ?? options.DefaultLanguage;
        options.DefaultTimeZone = section["DefaultTimeZone"] ?? options.DefaultTimeZone;
        options.SignInPath = section["SignInPath"] ?? options.SignInPath;
        options.AccountPath = section["AccountPath"] ?? options.AccountPath;
        options.NotificationPreferencesPath =
            section["NotificationPreferencesPath"] ?? options.NotificationPreferencesPath;
        options.UnsubscribePath = section["UnsubscribePath"] ?? options.UnsubscribePath;
        if (Enum.TryParse<MailUnsubscribeScope>(section["UnsubscribeScope"], true, out var scope))
            options.UnsubscribeScope = scope;

        options.MaxMailsPerMinute = Int(section["MaxMailsPerMinute"], options.MaxMailsPerMinute);
        options.MaxAttempts = Int(section["MaxAttempts"], options.MaxAttempts);
        if (TimeSpan.TryParse(section["FailedRetention"], CultureInfo.InvariantCulture, out var retention))
            options.FailedRetention = retention;

        if (Profile(section.GetSection("System")) is { } system)
            options.System = system;

        var protection = section.GetSection("Protection");
        options.Protection.TestMailbox = protection["TestMailbox"] ?? options.Protection.TestMailbox;
        if (bool.TryParse(protection["IsSendingToEveryone"], out var everyone))
            options.Protection.IsSendingToEveryone = everyone;

        foreach (var address in Values(protection.GetSection("AllowedAddresses")))
            options.Protection.AllowedAddresses.Add(address);

        foreach (var domain in Values(protection.GetSection("AllowedDomains")))
            options.Protection.AllowedDomains.Add(domain);

        foreach (var named in section.GetSection("Profiles").GetChildren())
        {
            if (Profile(named) is { } profile)
                options.Profiles[named.Key] = profile;
        }
    }

    private static IEnumerable<string> Values(IConfigurationSection section) =>
        section.GetChildren().Select(c => c.Value).OfType<string>();

    private static int Int(string? value, int fallback) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;

    private static SenderProfile? Profile(IConfigurationSection section) =>
        section["Address"] is { Length: > 0 } address
            ? new SenderProfile(address) { DisplayName = section["DisplayName"], ReplyTo = section["ReplyTo"] }
            : null;
}
