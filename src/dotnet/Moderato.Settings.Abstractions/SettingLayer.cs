namespace Moderato.Settings.Abstractions;

/// <summary>Where the value of a setting comes from, weak to strong: a later layer overrides an earlier one
/// (ADR-0058).</summary>
public enum SettingLayer
{
    /// <summary>The initial value of the property in the module's settings class.</summary>
    Code = 0,

    /// <summary><c>appsettings</c> and environment variables: a starting default of the installation.</summary>
    Configuration = 1,

    /// <summary>The platform admin, for the whole installation; also exists without tenants.</summary>
    Platform = 2,

    /// <summary>The pricing plan of a tenant. Modelled only: nothing can be stored in it yet.</summary>
    Plan = 3,

    /// <summary>The admin of one tenant.</summary>
    Tenant = 4,

    /// <summary>A unit within a tenant. Modelled only: nothing can be stored in it yet.</summary>
    Unit = 5,

    /// <summary>One user. Modelled only: nothing can be stored in it yet.</summary>
    User = 6,
}
