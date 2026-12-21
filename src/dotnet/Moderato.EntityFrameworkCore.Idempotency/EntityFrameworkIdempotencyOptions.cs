using Microsoft.Extensions.Options;

namespace Moderato.EntityFrameworkCore.Idempotency;

/// <summary>Options of the EF Core idempotency stores (all modules).</summary>
public sealed class EntityFrameworkIdempotencyOptions
{
    /// <summary>
    /// How long a claim waits for another request's uncommitted claim of the same key before answering in flight (409);
    /// the session's <c>LOCK_TIMEOUT</c> during the claim only. Default 1 s; 1 ms to 1 min (validated).
    /// </summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(1);
}

/// <summary>Validates <see cref="EntityFrameworkIdempotencyOptions"/>.</summary>
internal sealed class EntityFrameworkIdempotencyOptionsValidator : IValidateOptions<EntityFrameworkIdempotencyOptions>
{
    private static readonly TimeSpan MaxLockTimeout = TimeSpan.FromMinutes(1);

    public ValidateOptionsResult Validate(string? name, EntityFrameworkIdempotencyOptions options) =>
        options.LockTimeout >= TimeSpan.FromMilliseconds(1) && options.LockTimeout <= MaxLockTimeout
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{nameof(EntityFrameworkIdempotencyOptions.LockTimeout)} must be between 1 ms and 1 minute.");
}
