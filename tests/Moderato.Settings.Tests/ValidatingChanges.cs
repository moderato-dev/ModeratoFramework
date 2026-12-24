using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings.Tests;

public sealed class ValidatingChanges : IDisposable
{
    private const string Min = "Shop:Seats:Min";
    private const string Max = "Shop:Seats:Max";

    private static readonly TenantId Acme = new(Guid.Parse("01980000-0000-7000-8000-00000000000a"));

    private readonly StoredValues _stored = new();
    private readonly ServiceProvider _services;

    public ValidatingChanges()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<ISettingValueSource>(_stored);
        services.AddSettings<SeatSettings>("Shop:Seats", settings => settings
                .Setting(s => s.Min, SettingLayer.Platform, SettingLayer.Tenant)
                .Setting(s => s.Max, SettingLayer.Platform, SettingLayer.Tenant)
                .ChangedWith(SettingLayer.Platform, "shop.settings.manage-platform")
                .ChangedWith(SettingLayer.Tenant, "shop.settings.manage-tenant"))
            .Validate(settings => settings.Min <= settings.Max, "Min must not be above Max.");
        _services = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        _services.Dispose();
        _stored.Dispose();
    }

    [Theory]
    [InlineData(SettingLayer.Platform)]
    [InlineData(SettingLayer.Tenant)]
    public void A_reset_repairs_a_stored_value_that_is_no_longer_valid(SettingLayer layer)
    {
        _stored.Store(layer, ScopeOf(layer), Min, "50");

        Assert.True(Validate(layer, change => change.Reset(s => s.Min)).IsSuccess);
    }

    [Theory]
    [InlineData(SettingLayer.Platform)]
    [InlineData(SettingLayer.Tenant)]
    public void A_reset_that_makes_the_combination_invalid_is_refused(SettingLayer layer)
    {
        _stored.Store(layer, ScopeOf(layer), Min, "15");
        _stored.Store(layer, ScopeOf(layer), Max, "20");

        Assert.True(Validate(layer, change => change.Reset(s => s.Max)).IsFailure);
        Assert.True(Validate(layer, change => change.Reset(s => s.Max).Reset(s => s.Min)).IsSuccess);
    }

    [Fact]
    public void A_reset_of_a_tenant_is_checked_against_the_value_of_the_platform()
    {
        _stored.Store(SettingLayer.Platform, ISettingValueSource.PlatformScope, Max, "5");
        _stored.Store(SettingLayer.Tenant, Acme.ToString(), Max, "20");

        Assert.True(Validate(SettingLayer.Tenant, change => change.Set(s => s.Min, 8)).IsSuccess);
        Assert.True(Validate(SettingLayer.Tenant, change => change.Set(s => s.Min, 8).Reset(s => s.Max)).IsFailure);
    }

    private static string ScopeOf(SettingLayer layer) =>
        layer == SettingLayer.Tenant ? Acme.ToString() : ISettingValueSource.PlatformScope;

    private Result<SettingsUpdate, ChangeSettingsError> Validate(
        SettingLayer layer,
        Action<SettingChanges<SeatSettings>> change)
    {
        var changes = new SettingChanges<SeatSettings>();
        change(changes);
        return _services.GetServices<SettingsDefinition>()
            .OfType<SettingsDefinition<SeatSettings>>()
            .Single()
            .Check(_services, layer, ScopeOf(layer), changes);
    }

    private sealed class SeatSettings
    {
        public int Min { get; set; } = 1;

        public int Max { get; set; } = 10;
    }
}
