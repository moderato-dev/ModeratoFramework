using Moderato.Settings.Abstractions;

namespace Moderato.Settings.Tests;

public enum Delivery
{
    Email,
    Post,
}

public sealed class OrderSettings
{
    public const string Section = "Shop:Orders";

    public int MaxTickets { get; set; } = 10;

    public string Greeting { get; set; } = "Hello";

    public Delivery Delivery { get; set; }

    public IReadOnlyList<string> Countries { get; set; } = ["BE"];

    public TimeSpan Hold { get; set; } = TimeSpan.FromMinutes(15);

    public static void Define(SettingsBuilder<OrderSettings> settings) => settings
        .Setting(s => s.MaxTickets, SettingLayer.Platform, SettingLayer.Tenant)
        .Setting(s => s.Greeting, SettingLayer.Tenant)
        .Setting(s => s.Delivery, SettingLayer.Platform)
        .Setting(s => s.Countries, SettingLayer.Platform)
        .Setting(s => s.Hold)
        .ChangedWith(SettingLayer.Platform, "shop.settings.manage-platform")
        .ChangedWith(SettingLayer.Tenant, "shop.settings.manage-tenant");
}
