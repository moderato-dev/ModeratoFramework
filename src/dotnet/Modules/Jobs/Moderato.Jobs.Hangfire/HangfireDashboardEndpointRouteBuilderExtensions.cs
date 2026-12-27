using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Jobs.Hangfire;

/// <summary>Maps Hangfire's dashboard of the job adapter.</summary>
public static class HangfireDashboardEndpointRouteBuilderExtensions
{
    /// <summary>Maps Hangfire's dashboard (default <c>/hangfire</c>), protected by
    /// <paramref name="authorizationPolicy"/>: there is no open variant. Recurring jobs are the adapter's own, so
    /// Hangfire's recurring page stays empty.</summary>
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
