namespace Moderato.Jobs.Abstractions;

/// <summary>Options for one scheduled job.</summary>
public sealed record JobOptions
{
    /// <summary>The longest deduplication key.</summary>
    public const int MaxDeduplicationKeyLength = 200;

    /// <summary>No options.</summary>
    public static JobOptions Default { get; } = new();

    /// <summary>
    /// While a job of the same job name and tenant with this key is pending (scheduled, enqueued, running or waiting
    /// for a retry), scheduling again adds nothing and returns that job's ID. Free again once the job succeeded, died
    /// or was cancelled. Best effort: it avoids duplicate work, the job must still be idempotent.
    /// Use the ID of what the job is about (<c>hold-42</c>).
    /// </summary>
    public string? DeduplicationKey
    {
        get;
        init
        {
            if (value is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(value, nameof(DeduplicationKey));
                if (value.Length > MaxDeduplicationKeyLength)
                {
                    throw new ArgumentException(
                        $"A deduplication key has at most {MaxDeduplicationKeyLength} characters.",
                        nameof(DeduplicationKey));
                }
            }

            field = value;
        }
    }

    /// <summary>Options with a deduplication key.</summary>
    /// <param name="key">The key, see <see cref="DeduplicationKey"/>.</param>
    /// <returns>The options.</returns>
    public static JobOptions Deduplicate(string key) => new() { DeduplicationKey = key };
}
