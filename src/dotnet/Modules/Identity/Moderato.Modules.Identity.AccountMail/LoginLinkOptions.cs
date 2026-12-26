namespace Moderato.Modules.Identity.AccountMail;

/// <summary>What people and administrators can do with logins.</summary>
public sealed class LoginLinkOptions
{
    internal bool IsMergingAllowed { get; private set; }

    /// <summary>Two users of one person can become one: by the person, who signs in with both, and by an
    /// administrator with <c>identity.users.merge</c>. Modules re-point their records on
    /// <c>AppUsersMergedIntegrationEvent</c>.</summary>
    /// <returns>The same options.</returns>
    public LoginLinkOptions AllowMerging()
    {
        IsMergingAllowed = true;
        return this;
    }
}
