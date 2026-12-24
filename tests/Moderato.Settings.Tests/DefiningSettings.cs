using Microsoft.Extensions.DependencyInjection;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings.Tests;

public sealed class DefiningSettings
{
    [Fact]
    public void The_key_is_the_configuration_path()
    {
        var definition = Definition(OrderSettings.Define);

        Assert.Equal(
            ["Shop:Orders:MaxTickets", "Shop:Orders:Greeting", "Shop:Orders:Delivery", "Shop:Orders:Countries",
                "Shop:Orders:Hold"],
            definition.Settings.Select(setting => setting.Key));
    }

    [Fact]
    public void A_property_without_a_definition_is_refused()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => Definition(settings => settings.Setting(s => s.MaxTickets)));

        Assert.Contains("OrderSettings.Greeting is not defined", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_layer_without_a_permission_is_refused()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Definition(settings => settings
            .Setting(s => s.MaxTickets, SettingLayer.Tenant)
            .Setting(s => s.Greeting)
            .Setting(s => s.Delivery)
            .Setting(s => s.Countries)
            .Setting(s => s.Hold)));

        Assert.Contains("ChangedWith(SettingLayer.Tenant", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SettingLayer.Code)]
    [InlineData(SettingLayer.Configuration)]
    public void Code_and_configuration_are_not_listed(SettingLayer layer) =>
        Assert.Throws<ArgumentException>(() => Definition(settings => settings.Setting(s => s.MaxTickets, layer)));

    [Theory]
    [InlineData(SettingLayer.Plan)]
    [InlineData(SettingLayer.Unit)]
    [InlineData(SettingLayer.User)]
    public void A_layer_that_is_only_modelled_is_refused_even_with_a_permission(SettingLayer layer)
    {
        var exception = Assert.Throws<ArgumentException>(() => Definition(settings => settings
            .Setting(s => s.MaxTickets, layer)
            .Setting(s => s.Greeting)
            .Setting(s => s.Delivery)
            .Setting(s => s.Countries)
            .Setting(s => s.Hold)
            .ChangedWith(layer, "shop.settings.manage")));

        Assert.Contains($"the {layer} layer", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_setting_defined_twice_is_refused() =>
        Assert.Throws<ArgumentException>(
            () => Definition(settings => settings.Setting(s => s.Hold).Setting(s => s.Hold)));

    [Fact]
    public void A_default_outside_its_limit_is_refused()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Definition(settings =>
        {
            OrderSettings.Define(settings);
            settings.Limit(s => s.MaxTickets, SettingLimit.Range(1, 9));
        }));

        Assert.Contains("1 to 9", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_expression_that_names_no_property_is_refused() =>
        Assert.Throws<ArgumentException>(() => Definition(settings => settings.Setting(s => s.Greeting.Length)));

    [Fact]
    public void Two_classes_never_share_a_section()
    {
        var services = new ServiceCollection();
        services.AddSettings<OrderSettings>(OrderSettings.Section, OrderSettings.Define);

        Assert.Throws<InvalidOperationException>(
            () => services.AddSettings<OtherSettings>(OrderSettings.Section, _ => { }));
    }

    [Theory]
    [InlineData("Shop:Orders:MaxTickets", "12", true)]
    [InlineData("Shop:Orders:MaxTickets", "\"twelve\"", false)]
    [InlineData("Shop:Orders:Greeting", "null", false)]
    public void Knows_whether_a_stored_value_still_fits(string key, string json, bool isReadable) =>
        Assert.Equal(
            isReadable,
            Definition(OrderSettings.Define).Settings.Single(setting => setting.Key == key).CanRead(json));

    private static SettingsDefinition Definition(Action<SettingsBuilder<OrderSettings>> define)
    {
        var services = new ServiceCollection();
        services.AddSettings(OrderSettings.Section, define);
        return services.Select(service => service.ImplementationInstance).OfType<SettingsDefinition>().Single();
    }

    private sealed class OtherSettings;
}
