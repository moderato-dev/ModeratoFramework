using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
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

    public SecretReference? ApiKey { get; set; }

    public SecretReference? SigningKey { get; set; }
}

// One instance of an app: two of them on the same database are two instances.
public sealed class ShopApp : IAsyncDisposable
{
    public static readonly TenantId Acme = new(Guid.Parse("01980000-0000-7000-8000-00000000000a"));
    public static readonly TenantId Globex = new(Guid.Parse("01980000-0000-7000-8000-00000000000b"));

    // The instances of one app share it.
    private static readonly KeyRing Keys = new();

    private readonly IHost _host;
    private readonly LogLines _logs;

    private ShopApp(IHost host, FakeTimeProvider time, LogLines logs)
    {
        _host = host;
        _logs = logs;
        Time = time;
    }

    public FakeTimeProvider Time { get; }

    public IReadOnlyCollection<string> Logs => _logs.Lines;

    public IServiceProvider Services => _host.Services;

    public static async Task<ShopApp> StartAsync(
        string connectionString,
        ISecretStore? secretStore = null,
        Action<IServiceCollection>? configure = null)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        var logs = new LogLines();
        builder.Services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        Keys.AddTo(builder.Services);
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddModeratoMultiTenancy();
        builder.Services.AddPermissions(ShopSettings.ManagePlatform, ShopSettings.ManageTenant);
        builder.Services.AddSettings<ShopSettings>(ShopSettings.Section, settings => settings
                .Setting(s => s.MaxTickets, SettingLayer.Platform, SettingLayer.Tenant)
                .Setting(s => s.MinTickets, SettingLayer.Tenant)
                .Setting(s => s.Greeting, SettingLayer.Tenant)
                .Setting(s => s.ApiKey, SettingLayer.Platform, SettingLayer.Tenant)
                .Setting(s => s.SigningKey, SettingLayer.Tenant)
                .ChangedWith(SettingLayer.Platform, ShopSettings.ManagePlatform)
                .ChangedWith(SettingLayer.Tenant, ShopSettings.ManageTenant))
            .Validate(settings => settings.MaxTickets > 0, "MaxTickets must be positive.")
            .Validate(settings => settings.MinTickets <= settings.MaxTickets, "MinTickets is above MaxTickets.");
        if (secretStore is not null)
            builder.Services.AddSecretStore(_ => secretStore);
        builder.AddSettingsModule(settings =>
        {
            settings.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
            if (secretStore is null)
                settings.UseDatabaseSecretStore();
        });
        builder.AddModeratoJobs(jobs => jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = false));
        builder.AddModeratoMessaging(
            messaging => messaging.UseInProcess().ConfigureRelay(relay => relay.IsEnabled = false));
        configure?.Invoke(builder.Services);
        var host = builder.Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        return new ShopApp(host, time, logs);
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
        SettingLayer? layer = null,
        CancellationToken? cancellationToken = null)
    {
        using var scope = AdminScope(
            tenantId,
            permission ?? (tenantId is null ? ShopSettings.ManagePlatform : ShopSettings.ManageTenant));
        return await scope.ServiceProvider.GetRequiredService<ISettingsWriter>().ChangeAsync(
            layer ?? (tenantId is null ? SettingLayer.Platform : SettingLayer.Tenant),
            change,
            cancellationToken ?? TestContext.Current.CancellationToken);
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
