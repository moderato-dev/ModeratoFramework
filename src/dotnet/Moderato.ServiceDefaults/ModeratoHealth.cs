using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Moderato.ServiceDefaults;

/// <summary>
/// Health check conventions: <c>/health/live</c> runs no checks, <c>/health/ready</c> runs the checks tagged
/// <see cref="ReadyTag"/>.
/// </summary>
public static class ModeratoHealth
{
    /// <summary>
    /// The tag of a check that decides readiness (database, broker). Without it a check runs nowhere.
    /// </summary>
    public const string ReadyTag = "ready";

    /// <summary>Path of the liveness endpoint.</summary>
    public const string LivePath = "/health/live";

    /// <summary>Path of the readiness endpoint.</summary>
    public const string ReadyPath = "/health/ready";

    /// <summary>Adds a check that counts for <c>/health/ready</c>. Modules call this for their database.</summary>
    public static IHealthChecksBuilder AddReadinessCheck<THealthCheck>(this IHealthChecksBuilder builder, string name)
        where THealthCheck : class, IHealthCheck
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddCheck<THealthCheck>(name, failureStatus: null, tags: [ReadyTag]);
    }

    /// <summary>Adds a delegate check that counts for <c>/health/ready</c>.</summary>
    public static IHealthChecksBuilder AddReadinessCheck(
        this IHealthChecksBuilder builder, string name, Func<CancellationToken, Task<HealthCheckResult>> check)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(check);
        return builder.AddAsyncCheck(name, check, tags: [ReadyTag]);
    }
}
