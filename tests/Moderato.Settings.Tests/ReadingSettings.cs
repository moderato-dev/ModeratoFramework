using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings.Tests;

public sealed class ReadingSettings : IDisposable
{
    private const string MaxTickets = "Shop:Orders:MaxTickets";

    private static readonly TenantId Acme = new(Guid.Parse("01980000-0000-7000-8000-00000000000a"));
    private static readonly TenantId Globex = new(Guid.Parse("01980000-0000-7000-8000-00000000000b"));

    private readonly StoredValues _stored = new();

    public void Dispose() => _stored.Dispose();

    [Fact]
    public void Without_anything_set_the_value_in_code_counts()
    {
        using var services = Services([]);

        var settings = Read(services);

        Assert.Equal(
            (10, "Hello", TimeSpan.FromMinutes(15)),
            (settings.MaxTickets, settings.Greeting, settings.Hold));
    }

    [Fact]
    public void Each_later_layer_overrides_the_ones_before_it()
    {
        using var services = Services(new() { [MaxTickets] = "20" });
        Assert.Equal(20, Read(services, Acme).MaxTickets);

        _stored.Store(SettingLayer.Platform, ISettingValueSource.PlatformScope, MaxTickets, "30");
        Assert.Equal(30, Read(services, Acme).MaxTickets);

        _stored.Store(SettingLayer.Tenant, Acme.ToString(), MaxTickets, "40");
        Assert.Equal(40, Read(services, Acme).MaxTickets);
    }

    [Fact]
    public void A_tenant_reads_its_own_value_and_never_that_of_another_tenant()
    {
        using var services = Services([]);
        _stored.Store(SettingLayer.Tenant, Acme.ToString(), MaxTickets, "4");
        _stored.Store(SettingLayer.Tenant, Globex.ToString(), MaxTickets, "6");

        Assert.Equal(
            (4, 6, 10),
            (Read(services, Acme).MaxTickets, Read(services, Globex).MaxTickets, Read(services).MaxTickets));
    }

    [Fact]
    public void A_change_of_the_platform_reaches_tenants_that_were_already_read()
    {
        using var services = Services([]);
        Assert.Equal(10, Read(services, Acme).MaxTickets);

        _stored.Store(SettingLayer.Platform, ISettingValueSource.PlatformScope, MaxTickets, "8");

        Assert.Equal(8, Read(services, Acme).MaxTickets);
    }

    [Fact]
    public void One_scope_keeps_the_values_it_read_first()
    {
        using var services = Services([]);
        using var scope = services.CreateScope();
        var snapshot = scope.ServiceProvider.GetRequiredService<IOptionsSnapshot<OrderSettings>>();
        Assert.Equal(10, snapshot.Value.MaxTickets);

        _stored.Store(SettingLayer.Platform, ISettingValueSource.PlatformScope, MaxTickets, "8");

        Assert.Equal(10, snapshot.Value.MaxTickets);
    }

    [Fact]
    public void A_singleton_reads_a_tenant_by_its_ID()
    {
        using var services = Services([]);
        _stored.Store(SettingLayer.Tenant, Acme.ToString(), MaxTickets, "4");

        var monitor = services.GetRequiredService<IOptionsMonitor<OrderSettings>>();

        Assert.Equal((4, 10), (monitor.Get(Acme.ToString()).MaxTickets, monitor.CurrentValue.MaxTickets));
    }

    [Fact]
    public void A_name_that_is_not_a_tenant_is_an_error()
    {
        using var services = Services([]);
        var monitor = services.GetRequiredService<IOptionsMonitor<OrderSettings>>();

        Assert.Throws<InvalidOperationException>(() => monitor.Get("acme"));
    }

    [Fact]
    public void IOptions_is_refused_because_it_never_changes()
    {
        using var services = Services([]);

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.GetRequiredService<IOptions<OrderSettings>>().Value);

        Assert.Contains("IOptionsSnapshot<OrderSettings>", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_layer_that_may_not_set_a_value_is_ignored()
    {
        using var services = Services([]);

        _stored.Store(SettingLayer.Platform, ISettingValueSource.PlatformScope, "Shop:Orders:Greeting", "\"Hi\"");

        Assert.Equal("Hello", Read(services).Greeting);
    }

    [Fact]
    public void Stored_choices_and_lists_are_read()
    {
        using var services = Services([]);

        _stored.Store(SettingLayer.Platform, ISettingValueSource.PlatformScope, "Shop:Orders:Delivery", "\"Post\"");
        _stored.Store(
            SettingLayer.Platform,
            ISettingValueSource.PlatformScope,
            "Shop:Orders:Countries",
            "[\"NL\",\"FR\"]");

        var settings = Read(services);
        Assert.Equal(Delivery.Post, settings.Delivery);
        Assert.Equal(["NL", "FR"], settings.Countries);
    }

    [Fact]
    public void Configuration_sets_values_of_every_kind()
    {
        using var services = Services(new()
        {
            ["Shop:Orders:Greeting"] = "Hi",
            ["Shop:Orders:Delivery"] = "Post",
            ["Shop:Orders:Hold"] = "00:05:00",
            ["Shop:Orders:Countries:0"] = "NL",
            ["Shop:Orders:Countries:1"] = "FR",
        });

        var settings = Read(services);

        Assert.Equal(
            ("Hi", Delivery.Post, TimeSpan.FromMinutes(5)),
            (settings.Greeting, settings.Delivery, settings.Hold));
        Assert.Equal(["NL", "FR"], settings.Countries);
    }

    [Fact]
    public void An_unknown_key_in_configuration_is_an_error()
    {
        using var services = Services(new() { ["Shop:Orders:MaxTicket"] = "5" });

        var exception = Assert.Throws<InvalidOperationException>(() => Read(services));

        Assert.Contains("'Shop:Orders:MaxTicket' is not a setting", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Configuration_is_checked_when_the_host_starts()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration["Shop:Orders:MaxTicket"] = "5";
        builder.Services.AddSettings<OrderSettings>(OrderSettings.Section, OrderSettings.Define);
        using var host = builder.Build();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void The_validation_of_the_class_also_checks_the_values_of_a_tenant()
    {
        using var services = Services([]);
        _stored.Store(SettingLayer.Tenant, Acme.ToString(), MaxTickets, "0");

        Assert.Throws<OptionsValidationException>(() => Read(services, Acme));
        Assert.Equal(10, Read(services, Globex).MaxTickets);
    }

    [Fact]
    public void A_configured_value_of_another_type_is_an_error_that_names_the_key()
    {
        using var services = Services(new() { [MaxTickets] = "many" });

        var exception = Assert.Throws<InvalidOperationException>(() => Read(services));

        Assert.Contains(MaxTickets, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_the_settings_module_code_and_configuration_count_and_nothing_can_be_changed()
    {
        using var services = Services(new() { [MaxTickets] = "20" }, hasSettingsModule: false);
        using var scope = services.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<ISettingsWriter>().ChangeAsync<OrderSettings>(
            SettingLayer.Platform,
            change => change.Set(s => s.MaxTickets, 5),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.True(result.Error is SettingsErrors.NotChangeable);
        Assert.Equal(20, Read(services, Acme).MaxTickets);
    }

    [Fact]
    public void Without_tenants_the_platform_layer_is_the_last_one()
    {
        using var services = Services([], hasTenants: false);
        _stored.Store(SettingLayer.Platform, ISettingValueSource.PlatformScope, MaxTickets, "30");

        Assert.Equal(30, Read(services).MaxTickets);
    }

    private static OrderSettings Read(IServiceProvider services, TenantId? tenantId = null)
    {
        using var scope = services.CreateScope();
        if (tenantId is { } id)
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(id);
        return scope.ServiceProvider.GetRequiredService<IOptionsSnapshot<OrderSettings>>().Value;
    }

    private ServiceProvider Services(
        Dictionary<string, string?> configuration,
        bool hasSettingsModule = true,
        bool hasTenants = true)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(
            new ConfigurationBuilder().AddInMemoryCollection(configuration).Build());
        if (hasTenants)
            services.AddModeratoMultiTenancy();
        if (hasSettingsModule)
            services.AddSingleton<ISettingValueSource>(_stored);
        services.AddSettings<OrderSettings>(OrderSettings.Section, OrderSettings.Define)
            .Validate(settings => settings.MaxTickets > 0, "MaxTickets must be positive.");
        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
