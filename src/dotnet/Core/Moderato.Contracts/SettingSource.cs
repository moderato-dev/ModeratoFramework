using System.Text.Json.Serialization;

namespace Moderato.Contracts;

/// <summary>Who set a setting, as an admin screen tells it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SettingSource>))]
public enum SettingSource
{
    /// <summary>Nobody: the default of the app, in code or configuration.</summary>
    App,

    /// <summary>The platform admin, for every tenant.</summary>
    Platform,

    /// <summary>The admin of the tenant.</summary>
    Tenant,
}
