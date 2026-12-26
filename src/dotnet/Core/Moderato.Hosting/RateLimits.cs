using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Hosting;

// Who a request counts for, and how much is left. The keys hold tenant, application and user, so one that is at its
// limit stops nobody else.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class RateLimits(
    RateLimitsBuilder choice,
    IServiceProvider services,
    IOptionsMonitor<RateLimitSettings> settings,
    IOptions<WorkOriginOptions> origins,
    IHostEnvironment environment
)
{
    private static readonly RateLimitPartition<RateLimitCount> Unlimited =
        RateLimitPartition.GetNoLimiter(new RateLimitCount("", 0, TimeSpan.Zero));

    private string OwnApplication => origins.Value.Application ?? environment.ApplicationName;

    // A user over the own limit does not use up that of the application.
    public PartitionedRateLimiter<HttpContext> ForEveryEndpoint() => PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<HttpContext, RateLimitCount>(PerUser),
        PartitionedRateLimiter.Create<HttpContext, RateLimitCount>(PerApplication));

    public RateLimitPartition<RateLimitCount> Strict(HttpContext context)
    {
        var platform = settings.CurrentValue;
        return Limited(Key("strict", CallerOf(context)), platform.StrictRequests, platform.StrictWindow);
    }

    public static ValueTask RefuseAsync(OnRejectedContext context)
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        return ValueTask.CompletedTask;
    }

    // A request that matches no endpoint (the web app's files) is cheap, and one page load asks for many (#304).
    private RateLimitPartition<RateLimitCount> PerUser(HttpContext context)
    {
        if (context.GetEndpoint() is null)
            return Unlimited;

        var limits = LimitsOf(context);
        return Limited(Key("user", CallerOf(context)), limits.RequestsPerUser, limits.Window);
    }

    private RateLimitPartition<RateLimitCount> PerApplication(HttpContext context)
    {
        if (context.GetEndpoint() is null
            || UserOf(context) is null
            || ApplicationOf(context) is not { } application)
            return Unlimited;

        var limits = LimitsOf(context);
        return Limited(
            Key("application", TenantOf(context), application),
            limits.RequestsPerApplication,
            limits.Window);
    }

    // The key of the partition holds the limit, so a changed setting counts at once.
    private RateLimitPartition<RateLimitCount> Limited(string key, int permits, TimeSpan window) =>
        RateLimitPartition.Get(new RateLimitCount(key, permits, window), count => choice.Counter!(services, count));

    private string[] CallerOf(HttpContext context) => UserOf(context) is { } user
        ? [TenantOf(context), ApplicationOf(context) ?? "", user]
        : ["ip", ClientAddress.LimitKeyOf(context.Connection.RemoteIpAddress)];

    private RateLimitSettings LimitsOf(HttpContext context) =>
        UserOf(context) is not null && TenantOf(context) is { Length: > 0 } tenant
            ? settings.Get(tenant)
            : settings.CurrentValue;

    private static string? UserOf(HttpContext context) =>
        context.RequestServices.GetRequiredService<ICurrentUser>().UserId;

    private static string TenantOf(HttpContext context) =>
        context.RequestServices.GetService<ITenantContext>()?.TenantId?.ToString() ?? "";

    // Null: the app itself, in the user's browser.
    private string? ApplicationOf(HttpContext context) =>
        context.RequestServices.GetRequiredService<ICurrentOrigin>().Origin.Application is { } application
        && application != OwnApplication
            ? application
            : null;

    private static string Key(string kind, params IEnumerable<string> parts) =>
        string.Join('/', parts.Select(Uri.EscapeDataString).Prepend(kind));
}
