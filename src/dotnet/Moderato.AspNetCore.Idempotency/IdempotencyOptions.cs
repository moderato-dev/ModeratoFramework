using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Idempotency;

/// <summary>Idempotency settings; validated on start.</summary>
public sealed class IdempotencyOptions
{
    /// <summary>How long a key is kept, from its first request. Default 24 hours.</summary>
    public TimeSpan Retention { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// The <c>Retry-After</c> of the 409 for a request in flight (whole seconds, rounded up). Default 1 second.
    /// </summary>
    public TimeSpan InFlightRetryAfter { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The response headers stored and replayed. Default <c>Content-Type</c>, <c>Content-Language</c>, <c>Location</c>,
    /// <c>ETag</c>.
    /// </summary>
    public ISet<string> ReplayedHeaders { get; } =
        new HashSet<string>(["Content-Type", "Content-Language", "Location", "ETag"], StringComparer.OrdinalIgnoreCase);
}

/// <summary>Validates <see cref="IdempotencyOptions"/>.</summary>
internal sealed class IdempotencyOptionsValidator : IValidateOptions<IdempotencyOptions>
{
    public ValidateOptionsResult Validate(string? name, IdempotencyOptions options)
    {
        var failures = new List<string>();
        if (options.Retention <= TimeSpan.Zero)
            failures.Add($"{nameof(IdempotencyOptions)}.{nameof(IdempotencyOptions.Retention)} must be positive.");
        if (options.InFlightRetryAfter <= TimeSpan.Zero)
            failures.Add(
                $"{nameof(IdempotencyOptions)}.{nameof(IdempotencyOptions.InFlightRetryAfter)} must be positive.");
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
