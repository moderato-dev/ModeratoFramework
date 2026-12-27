using Microsoft.Extensions.Options;

namespace Moderato.EntityFrameworkCore;

/// <summary>Clean-up of the framework tables in every module's schema (<c>Moderato:ModuleTables</c>).</summary>
public sealed class ModuleTablesOptions
{
    /// <summary>The configuration section.</summary>
    public const string Section = "Moderato:ModuleTables";

    /// <summary>How long a processed message stays in the inbox. Longer than a message can come again (retries,
    /// dead-letter replay): after that its handler would run a second time. Default 30 days.</summary>
    public TimeSpan InboxRetention { get; set; } = TimeSpan.FromDays(30);

    /// <summary>The time between two clean-ups, also before the first. Default 1 hour; at most 1 day.</summary>
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromHours(1);
}

internal sealed class ModuleTablesOptionsValidator : IValidateOptions<ModuleTablesOptions>
{
    private static readonly TimeSpan MaxCleanupInterval = TimeSpan.FromDays(1);

    public ValidateOptionsResult Validate(string? name, ModuleTablesOptions options)
    {
        var failures = new List<string>();
        if (options.InboxRetention <= TimeSpan.Zero)
        {
            failures.Add(
                $"{ModuleTablesOptions.Section}:{nameof(ModuleTablesOptions.InboxRetention)} must be more than 0.");
        }

        if (options.CleanupInterval <= TimeSpan.Zero || options.CleanupInterval > MaxCleanupInterval)
        {
            failures.Add(
                $"{ModuleTablesOptions.Section}:{nameof(ModuleTablesOptions.CleanupInterval)} must be more than 0 and "
                + "at most 1 day.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
