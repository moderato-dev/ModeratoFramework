using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Jobs.Hangfire;

/// <summary>Maps Hangfire's dashboard of the job adapter.</summary>
public static class HangfireDashboardEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps Hangfire's dashboard over the adapter's storage, protected by <paramref name="authorizationPolicy"/> (there
    /// is no open variant). Jobs show their Moderato name; actions (delete, requeue) go through the adapter's filters.
    /// Recurring jobs are the adapter's, so Hangfire's recurring page stays empty. The connection string is not shown.
    /// </summary>
    /// <param name="endpoints">The app's endpoints.</param>
    /// <param name="authorizationPolicy">The policy a user needs (e.g. an operations permission).</param>
    /// <param name="pattern">The path; default <c>/hangfire</c>.</param>
    /// <returns>The endpoint, for more conventions.</returns>
    public static IEndpointConventionBuilder MapModeratoJobsDashboard(
        this IEndpointRouteBuilder endpoints,
        string authorizationPolicy,
        string pattern = "/hangfire")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(authorizationPolicy);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        var storage = endpoints.ServiceProvider.GetRequiredService<HangfireJobsStorage>();
        return endpoints.MapHangfireDashboardWithAuthorizationPolicy(
            authorizationPolicy,
            pattern,
            new DashboardOptions { DisplayStorageConnectionString = false },
            storage.Storage);
    }
}
