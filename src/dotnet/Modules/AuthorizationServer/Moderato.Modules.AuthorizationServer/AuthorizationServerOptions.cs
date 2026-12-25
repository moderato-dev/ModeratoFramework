namespace Moderato.Modules.AuthorizationServer;

/// <summary>The host's settings of the authorization server (<c>Moderato:AuthorizationServer</c>), validated on start.
/// The maximum lifetimes are read again for every token, so a change counts from the next one.</summary>
public sealed class AuthorizationServerOptions
{
    /// <summary>How long the user and permissions of a token may be remembered; zero: every call checks them. Required,
    /// no default: it is the longest time a lost role goes on. An ended connection or a revoked token stops at the next
    /// call, whatever this is.</summary>
    public TimeSpan? RememberTokenCheckFor { get; set; }

    /// <summary>The app's maximum lifetimes. All are required, no default.</summary>
    public MaximumTokenLifetimes MaximumLifetimes { get; set; } = new();

    /// <summary>The platform's maximum lifetimes; they can only shorten the app's.</summary>
    public MaximumTokenLifetimes PlatformMaximumLifetimes { get; set; } = new();

    /// <summary>The maximum lifetimes per tenant ID; they can only shorten the platform's.</summary>
    public IDictionary<string, MaximumTokenLifetimes> TenantMaximumLifetimes { get; } =
        new Dictionary<string, MaximumTokenLifetimes>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Clients that register themselves.</summary>
    public SelfRegistrationOptions SelfRegistration { get; set; } = new();

    /// <summary>The longest a personal key may live; every key has an expiry. Default 365 days.</summary>
    public TimeSpan PersonalKeyMaximumLifetime { get; set; } = TimeSpan.FromDays(365);

    /// <summary>What a tenant allows for personal keys, per tenant ID; it can only tighten the app's limits.</summary>
    public IDictionary<string, PersonalKeyTenantLimits> TenantPersonalKeys { get; } =
        new Dictionary<string, PersonalKeyTenantLimits>(StringComparer.OrdinalIgnoreCase);

    internal bool HasCertificates { get; set; }
}

/// <summary>What keeps clients that register themselves from filling the database.</summary>
public sealed class SelfRegistrationOptions
{
    /// <summary>New clients per IP address (IPv6: per /64) per <see cref="Window"/>, on each instance; products on
    /// the allow-list do not count. Default 20.</summary>
    public int PermitLimit { get; set; } = 20;

    /// <summary>Window of <see cref="PermitLimit"/>. Default 1 hour.</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromHours(1);

    /// <summary>How long a client that registered itself is kept without a connection. Default 1 day.</summary>
    public TimeSpan RemoveUnusedAfter { get; set; } = TimeSpan.FromDays(1);
}

/// <summary>The longest a token may live at one level; an empty value leaves it to the level above.</summary>
public sealed class MaximumTokenLifetimes
{
    /// <summary>The longest an access token works.</summary>
    public TimeSpan? AccessToken { get; set; }

    /// <summary>The longest a client stays connected without the user, counted from the moment the user connected it:
    /// refreshing does not extend it.</summary>
    public TimeSpan? RefreshToken { get; set; }

    /// <summary>The longest a client stays connected while it does not refresh; every refresh starts it
    /// again.</summary>
    public TimeSpan? UnusedRefreshToken { get; set; }
}

/// <summary>What a tenant allows for personal keys: it can switch keys off, allow fewer permission groups and shorten
/// the lifetime, never widen what the app allows. It counts for existing keys too.</summary>
public sealed class PersonalKeyTenantLimits
{
    /// <summary><see langword="false"/> switches personal keys off in the tenant. Default true.</summary>
    public bool IsAllowed { get; set; } = true;

    /// <summary>The permission groups a key may have in the tenant, within the app's; empty: all of
    /// the app's.</summary>
    public IList<string> Groups { get; } = [];

    /// <summary>The longest a key lives in the tenant; <see langword="null"/>: the app's
    /// <c>PersonalKeyMaximumLifetime</c>.</summary>
    public TimeSpan? MaximumLifetime { get; set; }
}
