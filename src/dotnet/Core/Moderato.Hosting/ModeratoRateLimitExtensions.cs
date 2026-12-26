using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.AspNetCore.Endpoints;
using Moderato.ServiceDefaults;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Hosting;

/// <summary>Limits on the calls of each user and each application.</summary>
public static class ModeratoRateLimitExtensions
{
    private const string Missing =
        "Choose how the calls to the app are counted: builder.AddModeratoRateLimits(limits => "
        + "limits.CountPerServer()), limits.CountWith(...) for an own counter, "
        + "e.g. one that all servers share, or limits.LeaveToGateway().";

    private const int MostRequests = 1_000_000;

    private static readonly SettingLimit Requests = SettingLimit.Range(1, MostRequests);
    private static readonly SettingLimit Windows =
        SettingLimit.Range(TimeSpan.FromSeconds(1), TimeSpan.FromHours(1));

    /// <summary>Limits the calls (<see cref="RateLimitSettings"/>): over a limit is a 429 with <c>Retry-After</c>.
    /// The host chooses how they are counted, no default; <c>UseModerato()</c> refuses to start without this line.
    /// </summary>
    /// <exception cref="InvalidOperationException">Nothing chosen, or two ways to count.</exception>
    public static IHostApplicationBuilder AddModeratoRateLimits(
        this IHostApplicationBuilder builder,
        Action<RateLimitsBuilder> choose)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(choose);

        var choice = new RateLimitsBuilder();
        choose(choice);
        if (!choice.IsChosen)
            throw new InvalidOperationException(Missing);

        var services = builder.Services;
        services.AddSingleton(choice);
        if (choice.Counter is null)
            return builder;

        services.AddPermissions(RateLimitPermissions.SettingsManagePlatform, RateLimitPermissions.SettingsManageTenant);
        services.AddSettings<RateLimitSettings>(RateLimitSettings.Section, limits => limits
            .Setting(s => s.RequestsPerUser, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.RequestsPerApplication, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.Window)
            .Setting(s => s.StrictRequests)
            .Setting(s => s.StrictWindow)
            .Limit(s => s.RequestsPerUser, Requests)
            .Limit(s => s.RequestsPerApplication, Requests)
            .Limit(s => s.Window, Windows)
            .Limit(s => s.StrictRequests, Requests)
            .Limit(s => s.StrictWindow, Windows)
            .OnlyLoweredByTenants(s => s.RequestsPerUser)
            .OnlyLoweredByTenants(s => s.RequestsPerApplication)
            .ChangedWith(SettingLayer.Platform, RateLimitPermissions.SettingsManagePlatform)
            .ChangedWith(SettingLayer.Tenant, RateLimitPermissions.SettingsManageTenant));
        services.AddSingleton<RateLimits>();
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<RateLimits>((options, limits) =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) => RateLimits.RefuseAsync(context);
            options.GlobalLimiter = limits.ForEveryEndpoint();
            options.AddPolicy(ModeratoPolicies.StrictRateLimit, limits.Strict);
        });
        return builder;
    }

    /// <summary>Applies the limits; <c>UseModerato()</c> calls it. After the user and the tenant of the request are
    /// known, before authorization.</summary>
    /// <exception cref="InvalidOperationException">No <see cref="AddModeratoRateLimits"/>.</exception>
    public static IApplicationBuilder UseModeratoRateLimits(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var choice = app.ApplicationServices.GetService<RateLimitsBuilder>()
            ?? throw new InvalidOperationException(Missing);
        return choice.Counter is null ? app : app.UseRateLimiter();
    }
}
