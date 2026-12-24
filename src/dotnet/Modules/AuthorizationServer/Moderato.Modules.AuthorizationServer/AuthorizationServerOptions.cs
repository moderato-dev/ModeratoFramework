namespace Moderato.Modules.AuthorizationServer;

/// <summary>The host's settings of the authorization server (<c>Moderato:AuthorizationServer</c>), validated on start.
/// The maximum lifetimes are read again for every token, so a change counts from the next one.</summary>
public sealed class AuthorizationServerOptions
{
    /// <summary>How long a token check may be remembered; zero: every call is checked. Required, no default: it is the
    /// longest time a blocked user or a revoked token goes on.</summary>
    public TimeSpan? RememberTokenCheckFor { get; set; }

    /// <summary>The app's maximum lifetimes. Both are required, no default.</summary>
    public MaximumTokenLifetimes MaximumLifetimes { get; set; } = new();

    /// <summary>The platform's maximum lifetimes; they can only shorten the app's.</summary>
    public MaximumTokenLifetimes PlatformMaximumLifetimes { get; set; } = new();

    /// <summary>The maximum lifetimes per tenant ID; they can only shorten the platform's.</summary>
    public IDictionary<string, MaximumTokenLifetimes> TenantMaximumLifetimes { get; } =
        new Dictionary<string, MaximumTokenLifetimes>(StringComparer.OrdinalIgnoreCase);

    internal bool HasCertificates { get; set; }
}

/// <summary>The longest a token may live at one level; an empty value leaves it to the level above.</summary>
public sealed class MaximumTokenLifetimes
{
    /// <summary>The longest an access token works.</summary>
    public TimeSpan? AccessToken { get; set; }

    /// <summary>The longest a client stays connected without the user, counted from the moment the user connected it:
    /// refreshing does not extend it.</summary>
    public TimeSpan? RefreshToken { get; set; }
}
