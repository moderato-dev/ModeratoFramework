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
        options.UnsubscribeScope =
            ReadEnum<MailUnsubscribeScope>(section, "UnsubscribeScope") ?? options.UnsubscribeScope;
        options.MaxMailsPerMinute = Read<int>(section, "MaxMailsPerMinute") ?? options.MaxMailsPerMinute;
        options.MaxAttempts = Read<int>(section, "MaxAttempts") ?? options.MaxAttempts;
        options.FailedRetention = Read<TimeSpan>(section, "FailedRetention") ?? options.FailedRetention;
        if (Profile(section.GetSection("System")) is { } system)
            options.System = system;

        var protection = section.GetSection("Protection");
        options.Protection.TestMailbox = protection["TestMailbox"] ?? options.Protection.TestMailbox;
        options.Protection.IsSendingToEveryone =
            Read<bool>(protection, "IsSendingToEveryone") ?? options.Protection.IsSendingToEveryone;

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

    private static T? Read<T>(IConfigurationSection section, string key)
        where T : struct, IParsable<T>
    {
        if (section[key] is not { Length: > 0 } text)
            return null;

        return T.TryParse(text, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidOperationException($"{section.Path}:{key} is '{text}'; use a valid {typeof(T).Name}.");
    }

    private static TEnum? ReadEnum<TEnum>(IConfigurationSection section, string key)
        where TEnum : struct, Enum
    {
        if (section[key] is not { Length: > 0 } text)
            return null;

        return Enum.TryParse<TEnum>(text, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : throw new InvalidOperationException(
                $"{section.Path}:{key} is '{text}'; use {string.Join(" or ", Enum.GetNames<TEnum>())}.");
    }

    private static SenderProfile? Profile(IConfigurationSection section) =>
        section["Address"] is { Length: > 0 } address
            ? new SenderProfile(address) { DisplayName = section["DisplayName"], ReplyTo = section["ReplyTo"] }
            : null;
}
