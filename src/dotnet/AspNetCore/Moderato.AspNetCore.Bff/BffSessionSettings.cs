namespace Moderato.AspNetCore.Bff;

/// <summary>How long a session lasts and when the screen locks: the settings of the platform and of each tenant
/// (<c>Moderato:Bff:Session</c>, ADR-0058). A tenant can only make the session times shorter. A change also counts for
/// the sessions that are open.</summary>
public sealed class BffSessionSettings
{
    /// <summary>The configuration section.</summary>
    public const string Section = $"{BffDefaults.SectionName}:Session";

    /// <summary>The session ends after this long without a request. Default 30 days (ADR-0047): the app-like
    /// sign-in.</summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromDays(30);

    /// <summary>The session ends this long after the sign-in, active or not. Default 90 days.</summary>
    public TimeSpan AbsoluteLifetime { get; set; } = TimeSpan.FromDays(90);

    /// <summary>The app asks the identity provider (with a refresh token) or the Windows directory again after this
    /// long: a blocked account loses the session, other groups change the roles. At least a minute. Default 15 minutes.
    /// No answer: the session goes on, and that is logged.</summary>
    public TimeSpan RecheckInterval { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>The web app covers the screen after this long without a key, click or touch; signing in again uncovers
    /// it. The session itself stays, so work in the background goes on. Default zero: off.</summary>
    public TimeSpan LockAfter { get; set; }
}

/// <summary>The permissions of the BFF.</summary>
public static class BffPermissions
{
    /// <summary>Changes the session settings of the platform; only for platform operators.</summary>
    public const string SettingsManagePlatform = "bff.settings.manage-platform";

    /// <summary>Changes the session settings of the own tenant.</summary>
    public const string SettingsManageTenant = "bff.settings.manage-tenant";

    /// <summary>Every permission.</summary>
    public static IReadOnlyList<string> All { get; } = [SettingsManagePlatform, SettingsManageTenant];
}
