using Microsoft.Extensions.Options;

namespace Moderato.Mail;

internal sealed class MailOptionsValidator : IValidateOptions<MailOptions>
{
    public ValidateOptionsResult Validate(string? name, MailOptions options)
    {
        string[] failures = [.. ProblemsOf(options)];
        return failures.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> ProblemsOf(MailOptions options)
    {
        const string section = MailOptions.SectionName;
        if (string.IsNullOrWhiteSpace(options.AppName))
            yield return $"{section}:{nameof(options.AppName)} is not set.";

        if (options.AppUrl is not { IsAbsoluteUri: true })
            yield return $"{section}:{nameof(options.AppUrl)} is not set to an absolute URL.";

        if (string.IsNullOrWhiteSpace(options.System?.Address))
            yield return $"{section}:{nameof(options.System)}:Address is not set: an app has one sender.";

        foreach (var (profile, sender) in options.Profiles)
        {
            if (string.IsNullOrWhiteSpace(sender.Address))
                yield return $"{section}:{nameof(options.Profiles)}:{profile}:Address is not set.";
        }

        if (!options.UnsubscribePath.StartsWith('/', StringComparison.Ordinal))
            yield return $"{section}:{nameof(options.UnsubscribePath)} must start with '/'.";

        var protection = options.Protection;
        if (!protection.IsOn && (protection.AllowedAddresses.Count > 0 || protection.AllowedDomains.Count > 0))
            yield return $"{section}:Protection lists addresses but {nameof(protection.TestMailbox)} is not set.";

        if (protection.IsOn && protection.IsSendingToEveryone)
        {
            yield return $"{section}:Protection has a {nameof(protection.TestMailbox)} and "
                + $"{nameof(protection.IsSendingToEveryone)}: choose one.";
        }

        if (options.MaxMailsPerMinute < 0)
            yield return $"{section}:{nameof(options.MaxMailsPerMinute)} is negative; use 0 for no limit.";

        if (options.MaxAttempts is < 1 or > 50)
            yield return $"{section}:{nameof(options.MaxAttempts)} is {options.MaxAttempts}; use 1 to 50.";

        if (options.FailedRetention < TimeSpan.FromDays(1))
            yield return $"{section}:{nameof(options.FailedRetention)} is shorter than a day.";
    }
}
