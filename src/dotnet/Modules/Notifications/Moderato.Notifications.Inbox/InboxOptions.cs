using Microsoft.Extensions.Options;

namespace Moderato.Notifications.Inbox;

/// <summary>What the client app sets for the inbox. Both values are required: no default (ADR-0071).</summary>
public sealed class InboxOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Notifications:Inbox";

    /// <summary>How often the bell asks for news.</summary>
    public TimeSpan? PollInterval { get; set; }

    /// <summary>How long an item is kept, from its creation.</summary>
    public TimeSpan? Retention { get; set; }
}

internal sealed class InboxOptionsValidator : IValidateOptions<InboxOptions>
{
    public ValidateOptionsResult Validate(string? name, InboxOptions options)
    {
        string[] failures = [.. ProblemsOf(options)];
        return failures.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> ProblemsOf(InboxOptions options)
    {
        const string section = InboxOptions.SectionName;
        if (options.PollInterval is null)
            yield return $"{section}:{nameof(options.PollInterval)} is not set: the app chooses how often to ask.";
        else if (options.PollInterval < TimeSpan.FromSeconds(5))
            yield return $"{section}:{nameof(options.PollInterval)} is shorter than 5 seconds.";

        if (options.Retention is null)
            yield return $"{section}:{nameof(options.Retention)} is not set: the app chooses how long it keeps items.";
        else if (options.Retention < TimeSpan.FromDays(1))
            yield return $"{section}:{nameof(options.Retention)} is shorter than a day.";
    }
}
