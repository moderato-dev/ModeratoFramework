using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Contracts;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings.Tests;

public sealed class LimitingSettings : IDisposable
{
    private const string Seats = "Shop:Limits:Seats";
    private const string Delivery = "Shop:Limits:Delivery";
    private const string CallsPerMinute = "Shop:Limits:CallsPerMinute";
    private const string Countries = "Shop:Limits:Countries";

    private static readonly TenantId Acme = new(Guid.Parse("01980000-0000-7000-8000-00000000000a"));

    private readonly StoredValues _stored = new();
    private readonly ServiceProvider _services;

    public LimitingSettings()
    {
        _services = Services([]);
    }

    public void Dispose()
    {
        _services.Dispose();
        _stored.Dispose();
    }

    [Theory]
    [InlineData(8, 6)]
    [InlineData(1, 2)]
    [InlineData(4, 4)]
    public void A_stored_number_outside_the_limit_counts_as_the_nearest_allowed_value(int stored, int used)
    {
        StorePlatformLimit(Seats, SettingLimit.Range(2, 6));
        StoreTenant(Seats, $"{stored}");

        Assert.Equal(used, Read(Acme).Seats);
    }

    [Fact]
    public void An_inherited_number_is_kept_within_the_limit_too()
    {
        StorePlatformLimit(Seats, SettingLimit.Range(1, 6));

        Assert.Equal((6, 6), (Read().Seats, Read(Acme).Seats));
    }

    [Theory]
    [InlineData(null, 50, 50)]
    [InlineData(null, 150, 100)]
    [InlineData("80", 90, 80)]
    [InlineData("200", 150, 150)]
    public void A_setting_that_tenants_only_lower_is_never_above_the_value_of_the_platform(
        string? platform,
        int tenant,
        int used)
    {
        if (platform is not null)
            _stored.Store(SettingLayer.Platform, "", CallsPerMinute, platform);
        StoreTenant(CallsPerMinute, $"{tenant}");

        Assert.Equal(used, Read(Acme).CallsPerMinute);
    }

    [Fact]
    public void A_tenant_that_raises_such_a_setting_is_refused_and_the_platform_is_not()
    {
        var refused = Check(SettingLayer.Tenant, change => change.Set(s => s.CallsPerMinute, 101));

        Assert.True(refused.IsFailure);
        Assert.Equal("at most 100", ((SettingsErrors.OutsideLimit)refused.Error.Value!).Limit.ToString());
        Assert.True(Check(SettingLayer.Tenant, change => change.Set(s => s.CallsPerMinute, 100)).IsSuccess);
        Assert.True(Check(SettingLayer.Platform, change => change.Set(s => s.CallsPerMinute, 101)).IsSuccess);
    }

    [Fact]
    public void A_tenant_cannot_limit_such_a_setting_above_the_value_of_the_platform() => Assert.IsType<
        SettingsErrors.LimitWidened>(
            Check(SettingLayer.Tenant, change => change.Limit(s => s.CallsPerMinute, SettingLimit.AtMost(101)))
                .Error.Value);

    [Fact]
    public void Only_a_number_or_duration_can_be_lowered() => Assert.Throws<InvalidOperationException>(
        () => new ServiceCollection().AddSettings<OnlyText>(
            "Shop:Text",
            settings => settings.Setting(s => s.Text).OnlyLoweredByTenants(s => s.Text)));

    [Fact]
    public void A_stored_choice_that_is_no_longer_allowed_counts_as_the_inherited_one()
    {
        _stored.Store(SettingLayer.Platform, "", Delivery, "\"Courier\"");
        StorePlatformLimit(Delivery, SettingLimit.OneOf(Shipping.Pickup, Shipping.Courier));
        StoreTenant(Delivery, "\"Post\"");

        Assert.Equal(Shipping.Courier, Read(Acme).Delivery);
    }

    [Fact]
    public void Without_any_allowed_choice_the_first_allowed_one_counts()
    {
        StorePlatformLimit(Delivery, SettingLimit.OneOf(Shipping.Pickup));

        Assert.Equal(Shipping.Pickup, Read(Acme).Delivery);
    }

    [Fact]
    public void A_list_with_an_item_that_is_not_allowed_counts_as_the_inherited_list()
    {
        _stored.Store(SettingLayer.Platform, "", Countries, "[\"NL\"]");
        StorePlatformLimit(Countries, SettingLimit.OneOf("NL", "BE"));
        StoreTenant(Countries, "[\"BE\",\"FR\"]");

        Assert.Equal(["NL"], Read(Acme).Countries);
    }

    [Fact]
    public void An_inherited_list_keeps_only_its_allowed_items()
    {
        StorePlatformLimit(Countries, SettingLimit.OneOf("NL", "FR"));

        Assert.Equal(["NL"], Read(Acme).Countries);
    }

    [Fact]
    public void A_locked_setting_ignores_the_value_of_the_tenant_until_it_is_unlocked()
    {
        StoreTenant(Seats, "4");
        _stored.Limit(SettingLayer.Platform, "", Seats, limit: null, isLocked: true);
        Assert.Equal(10, Read(Acme).Seats);

        _stored.Limit(SettingLayer.Platform, "", Seats, limit: null, isLocked: false);

        Assert.Equal(4, Read(Acme).Seats);
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(6, true)]
    public void A_tenant_changes_a_value_within_the_limit_of_the_platform_only(int seats, bool isAllowed)
    {
        StorePlatformLimit(Seats, SettingLimit.Range(1, 6));

        var result = Check(SettingLayer.Tenant, change => change.Set(s => s.Seats, seats));

        Assert.Equal(isAllowed, result.IsSuccess);
        Assert.True(isAllowed || result.Error is SettingsErrors.OutsideLimit { Setting: "Seats", Limit.Maximum: 6 });
    }

    [Fact]
    public void A_locked_setting_refuses_every_change_of_the_tenant_and_says_who_locked_it()
    {
        _stored.Limit(SettingLayer.Platform, "", Seats, limit: null, isLocked: true);
        Action<SettingChanges<ShopLimits>>[] changes =
        [
            change => change.Set(s => s.Seats, 4),
            change => change.Reset(s => s.Seats),
            change => change.Limit(s => s.Seats, SettingLimit.Range(1, 2)),
            change => change.Unlock(s => s.Seats),
        ];

        Assert.All(changes, change => Assert.True(
            Check(SettingLayer.Tenant, change).Error is SettingsErrors.Locked { By: SettingLayer.Platform }));
        Assert.True(Check(SettingLayer.Platform, change => change.Set(s => s.Seats, 4)).IsSuccess);
    }

    [Fact]
    public void A_layer_narrows_the_limit_above_it_and_never_widens_it()
    {
        StorePlatformLimit(Seats, SettingLimit.Range(2, 6));

        Assert.True(LimitSeats(SettingLayer.Tenant, SettingLimit.Range(3, 5)).IsSuccess);
        Assert.True(LimitSeats(SettingLayer.Tenant, SettingLimit.AtMost(5)).IsSuccess);
        Assert.True(LimitSeats(SettingLayer.Tenant, SettingLimit.OneOf(2, 4)).IsSuccess);
        Assert.True(LimitSeats(SettingLayer.Tenant, SettingLimit.Range(1, 5)).Error is SettingsErrors.LimitWidened);
        Assert.True(LimitSeats(SettingLayer.Tenant, SettingLimit.OneOf(4, 8)).Error is SettingsErrors.LimitWidened);
        Assert.True(LimitSeats(SettingLayer.Platform, SettingLimit.Range(1, 51)).Error is SettingsErrors.LimitWidened);
    }

    [Fact]
    public void A_limit_that_was_stored_before_the_one_above_got_tighter_does_not_widen_it()
    {
        _stored.Limit(SettingLayer.Tenant, Acme.ToString(), Seats, SettingLimit.Range(1, 20));
        StorePlatformLimit(Seats, SettingLimit.Range(1, 6));
        StoreTenant(Seats, "15");
        Assert.Equal(6, Read(Acme).Seats);

        _stored.Limit(SettingLayer.Tenant, Acme.ToString(), Seats, SettingLimit.Range(10, 20));

        Assert.Equal(6, Read(Acme).Seats);
    }

    [Fact]
    public void A_layer_that_tightens_its_limit_changes_its_own_value_in_the_same_call()
    {
        _stored.Store(SettingLayer.Platform, "", Seats, "8");
        var limit = SettingLimit.Range(1, 6);

        Assert.True(LimitSeats(SettingLayer.Platform, limit).Error is SettingsErrors.OutsideLimit);
        Assert.True(Check(
            SettingLayer.Platform,
            change => change.Limit(s => s.Seats, limit).Set(s => s.Seats, 5)).IsSuccess);
    }

    [Fact]
    public void A_limit_that_makes_no_sense_is_refused()
    {
        Assert.True(LimitSeats(SettingLayer.Platform, SettingLimit.Range(6, 2)).Error is SettingsErrors.Invalid);
        Assert.True(LimitSeats(SettingLayer.Platform, SettingLimit.Range<int>(null, null)).Error
            is SettingsErrors.Invalid);
        Assert.True(LimitSeats(SettingLayer.Platform, SettingLimit.OneOf<int>()).Error is SettingsErrors.Invalid);
    }

    [Fact]
    public void Only_a_number_with_a_range_is_corrected_to_the_nearest_value()
    {
        Assert.True(Check(SettingLayer.Platform, change => change
            .Limit(s => s.Seats, SettingLimit.AtMost(6))
            .Correct(s => s.Seats, SettingCorrection.Nearest)).IsSuccess);
        Assert.True(Check(SettingLayer.Platform, change => change
            .Limit(s => s.Seats, SettingLimit.OneOf(2, 4))
            .Correct(s => s.Seats, SettingCorrection.Nearest)).Error is SettingsErrors.Invalid);
        Assert.True(Check(SettingLayer.Platform, change => change
            .Limit(s => s.Delivery, SettingLimit.OneOf(Shipping.Post))
            .Correct(s => s.Delivery, SettingCorrection.Nearest)).Error is SettingsErrors.Invalid);
    }

    [Fact]
    public void A_lock_keeps_the_limit_of_its_layer_and_the_other_way_round()
    {
        StorePlatformLimit(Seats, SettingLimit.Range(1, 6));

        var locked = Check(SettingLayer.Platform, change => change.Lock(s => s.Seats)).Value.Limits[Seats];
        var removed = Check(SettingLayer.Platform, change => change.RemoveLimit(s => s.Seats)).Value.Limits[Seats];

        Assert.Equal(new StoredSettingLimit(SettingLimit.Range(1, 6).ToJson(), IsLocked: true), locked);
        Assert.Null(removed);
    }

    [Fact]
    public void The_platform_limits_a_setting_that_only_tenants_set_and_a_tenant_never_one_of_the_platform()
    {
        Assert.True(Check(
            SettingLayer.Platform,
            change => change.Limit(s => s.Greeting, SettingLimit.OneOf("Hello", "Hi"))).IsSuccess);
        Assert.Throws<InvalidOperationException>(() => Check(
            SettingLayer.Tenant,
            change => change.Lock(s => s.Hold)));
    }

    [Fact]
    public void A_limit_of_another_type_is_a_mistake_in_the_code()
    {
        Assert.Throws<InvalidOperationException>(() => LimitSeats(
            SettingLayer.Platform,
            SettingLimit.Range(1L, 6L)));
        Assert.Throws<InvalidOperationException>(() => Check(
            SettingLayer.Platform,
            change => change.Limit(s => s.Delivery, SettingLimit.Range(1, 6))));
    }

    [Fact]
    public void A_configured_value_outside_the_limit_in_code_is_an_error()
    {
        using var services = Services(new() { [Seats] = "51" });

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.GetRequiredService<IOptionsMonitor<ShopLimits>>().CurrentValue);

        Assert.Contains("1 to 50", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_screen_sees_the_layer_the_limit_and_who_locked_the_setting()
    {
        var code = Inspect(Acme);
        Assert.Equal((10, SettingLayer.Code, null, false), (code.Value, code.SetIn, code.LockedBy, code.IsLocked));

        StoreTenant(Seats, "4");
        StorePlatformLimit(Seats, SettingLimit.AtMost(6));
        var tenant = Inspect(Acme);
        Assert.Equal((4, SettingLayer.Tenant), (tenant.Value, tenant.SetIn));
        Assert.Equal((1, 6), (tenant.Limit?.Minimum, tenant.Limit?.Maximum));

        _stored.Store(SettingLayer.Platform, "", Seats, "5");
        _stored.Limit(SettingLayer.Platform, "", Seats, limit: null, isLocked: true);
        var locked = Inspect(Acme);
        var platform = Inspect();
        Assert.Equal(
            (5, SettingLayer.Platform, SettingLayer.Platform, true),
            (locked.Value, locked.SetIn, locked.LockedBy, locked.IsLocked));
        Assert.Equal((SettingLayer.Platform, false), (platform.LockedBy, platform.IsLocked));
    }

    [Fact]
    public void The_api_tells_who_set_a_value_and_only_to_whom_it_is_locked_by_whom()
    {
        Assert.Equal(Origin(SettingSource.App), Inspect(Acme).ToOrigin());

        StoreTenant(Seats, "4");
        Assert.Equal(Origin(SettingSource.Tenant), Inspect(Acme).ToOrigin());

        _stored.Store(SettingLayer.Platform, "", Seats, "5");
        _stored.Limit(SettingLayer.Platform, "", Seats, limit: null, isLocked: true);
        Assert.Equal(Origin(SettingSource.Platform, SettingSource.Platform), Inspect(Acme).ToOrigin());
        Assert.Equal(Origin(SettingSource.Platform), Inspect().ToOrigin());
    }

    [Fact]
    public void A_screen_sees_that_a_value_comes_from_configuration()
    {
        using var services = Services(new() { [Seats] = "12" });

        var state = Inspect(services: services);

        Assert.Equal((12, SettingLayer.Configuration), (state.Value, state.SetIn));
        Assert.Equal(Origin(SettingSource.App), state.ToOrigin());
    }

    private static SettingOrigin Origin(SettingSource setIn, SettingSource? lockedBy = null) =>
        new() { SetIn = setIn, LockedBy = lockedBy };

    private void StoreTenant(string key, string json) => _stored.Store(SettingLayer.Tenant, Acme.ToString(), key, json);

    private void StorePlatformLimit(string key, SettingLimit limit) =>
        _stored.Limit(SettingLayer.Platform, ISettingValueSource.PlatformScope, key, limit);

    private ShopLimits Read(TenantId? tenantId = null) =>
        _services.GetRequiredService<IOptionsMonitor<ShopLimits>>().Get(tenantId?.ToString());

    private SettingState<int> Inspect(TenantId? tenantId = null, ServiceProvider? services = null)
    {
        using var scope = (services ?? _services).CreateScope();
        if (tenantId is { } id)
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(id);
        return scope.ServiceProvider.GetRequiredService<ISettingInspector>().Inspect((ShopLimits s) => s.Seats);
    }

    private Result<SettingsUpdate, ChangeSettingsError> LimitSeats(SettingLayer layer, SettingLimit limit) =>
        Check(layer, change => change.Limit(s => s.Seats, limit));

    private Result<SettingsUpdate, ChangeSettingsError> Check(
        SettingLayer layer,
        Action<SettingChanges<ShopLimits>> change)
    {
        var changes = new SettingChanges<ShopLimits>();
        change(changes);
        return _services.GetServices<SettingsDefinition>().OfType<SettingsDefinition<ShopLimits>>().Single().Check(
            _services,
            layer,
            layer == SettingLayer.Tenant ? Acme.ToString() : ISettingValueSource.PlatformScope,
            changes);
    }

    private ServiceProvider Services(Dictionary<string, string?> configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(
            new ConfigurationBuilder().AddInMemoryCollection(configuration).Build());
        services.AddModeratoMultiTenancy();
        services.AddSingleton<ISettingValueSource>(_stored);
        services.AddSettings<ShopLimits>("Shop:Limits", settings => settings
            .Setting(s => s.Seats, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.Delivery, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.Hold, SettingLayer.Platform)
            .Setting(s => s.Countries, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.Greeting, SettingLayer.Tenant)
            .Setting(s => s.CallsPerMinute, SettingLayer.Platform, SettingLayer.Tenant)
            .OnlyLoweredByTenants(s => s.CallsPerMinute)
            .Limit(s => s.Seats, SettingLimit.Range(1, 50))
            .ChangedWith(SettingLayer.Platform, "shop.settings.manage-platform")
            .ChangedWith(SettingLayer.Tenant, "shop.settings.manage-tenant"));
        return services.BuildServiceProvider();
    }

    private sealed class OnlyText
    {
        public string Text { get; set; } = "";
    }

    private sealed class ShopLimits
    {
        public int Seats { get; set; } = 10;

        public Shipping Delivery { get; set; }

        public IReadOnlyList<string> Countries { get; set; } = ["BE", "NL"];

        public string Greeting { get; set; } = "Hello";

        public int CallsPerMinute { get; set; } = 100;

        public TimeSpan Hold { get; set; } = TimeSpan.FromMinutes(15);
    }
}

public enum Shipping
{
    Post,
    Courier,
    Pickup,
}
