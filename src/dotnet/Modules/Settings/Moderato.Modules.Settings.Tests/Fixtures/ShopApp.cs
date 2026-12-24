using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Context;
using Moderato.Jobs;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Tests.Fixtures;

public sealed class ShopSettings
{
    public const string Section = "Shop:Orders";
    public const string ManagePlatform = "shop.settings.manage-platform";
    public const string ManageTenant = "shop.settings.manage-tenant";

    public int MaxTickets { get; set; } = 10;

    public int MinTickets { get; set; }

    public string Greeting { get; set; } = "Hello";
}

// One instance of an app: two of them on the same database are two instances.
public sealed class ShopApp : IAsyncDisposable
{
    public static readonly TenantId Acme = new(Guid.Parse("01980000-0000-7000-8000-00000000000a"));
    public static readonly TenantId Globex = new(Guid.Parse("01980000-0000-7000-8000-00000000000b"));

    private readonly IHost _host;

    private ShopApp(IHost host, FakeTimeProvider time)
    {
        _host = host;
        Time = time;
    }

    public FakeTimeProvider Time { get; }

    public IServiceProvider Services => _host.Services;

    public static async Task<ShopApp> StartAsync(string connectionString)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddLogging();
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddModeratoMultiTenancy();
        builder.Services.AddPermissions(ShopSettings.ManagePlatform, ShopSettings.ManageTenant);
        builder.Services.AddSettings<ShopSettings>(ShopSettings.Section, settings => settings
                .Setting(s => s.MaxTickets, SettingLayer.Platform, SettingLayer.Tenant)
                .Setting(s => s.MinTickets, SettingLayer.Tenant)
                .Setting(s => s.Greeting, SettingLayer.Tenant)
                .ChangedWith(SettingLayer.Platform, ShopSettings.ManagePlatform)
                .ChangedWith(SettingLayer.Tenant, ShopSettings.ManageTenant))
            .Validate(settings => settings.MaxTickets > 0, "MaxTickets must be positive.")
            .Validate(settings => settings.MinTickets <= settings.MaxTickets, "MinTickets is above MaxTickets.");
        builder.AddSettingsModule(settings => settings.UseSqlServer(
            connectionString,
            sql => sql.EnableRetryOnFailure()));
        builder.AddModeratoJobs(jobs => jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = false));
        builder.AddModeratoMessaging(
            messaging => messaging.UseInProcess().ConfigureRelay(relay => relay.IsEnabled = false));
        var host = builder.Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        return new ShopApp(host, time);
    }

    public int MaxTickets(TenantId? tenantId = null) => Read(tenantId).MaxTickets;

    public ShopSettings Read(TenantId? tenantId = null)
    {
        using var scope = Scope(tenantId);
        return scope.ServiceProvider.GetRequiredService<IOptionsSnapshot<ShopSettings>>().Value;
    }

    public Task RunJobsAsync() => Services.GetRequiredService<InMemoryJobs>().AdvanceAsync(
        TimeSpan.FromMinutes(5),
        Time.Advance,
        TestContext.Current.CancellationToken);

    public async Task<Result<int, ChangeSettingsError>> CountTenantsToCorrectAsync(
        Action<SettingChanges<ShopSettings>> change)
    {
        using var scope = AdminScope(tenantId: null, ShopSettings.ManagePlatform);
        return await scope.ServiceProvider.GetRequiredService<ISettingsWriter>().CountTenantsToCorrectAsync(
            change,
            TestContext.Current.CancellationToken);
    }

    public async Task ChangeAsync(TenantId? tenantId, Action<SettingChanges<ShopSettings>> change) =>
        Assert.True((await TryChangeAsync(tenantId, change)).IsSuccess);

    public async Task<Result<ChangeSettingsError>> TryChangeAsync(
        TenantId? tenantId,
        Action<SettingChanges<ShopSettings>> change,
        string? permission = null,
        SettingLayer? layer = null)
    {
        using var scope = AdminScope(
            tenantId,
            permission ?? (tenantId is null ? ShopSettings.ManagePlatform : ShopSettings.ManageTenant));
        return await scope.ServiceProvider.GetRequiredService<ISettingsWriter>().ChangeAsync(
            layer ?? (tenantId is null ? SettingLayer.Platform : SettingLayer.Tenant),
            change,
            TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
    }

    private IServiceScope AdminScope(TenantId? tenantId, string permission)
    {
        var scope = Scope(tenantId);
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(
            "admin-1",
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("permission", permission)], "Test")));
        return scope;
    }

    private IServiceScope Scope(TenantId? tenantId)
    {
        var scope = Services.CreateScope();
        if (tenantId is { } id)
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(id);
        return scope;
    }
}
