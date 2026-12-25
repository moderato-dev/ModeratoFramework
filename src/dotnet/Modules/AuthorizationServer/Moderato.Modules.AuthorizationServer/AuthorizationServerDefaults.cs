namespace Moderato.Modules.AuthorizationServer;

/// <summary>Names and paths of the authorization server.</summary>
public static class AuthorizationServerDefaults
{
    /// <summary>The configuration section of <see cref="AuthorizationServerOptions"/>.</summary>
    public const string SectionName = "Moderato:AuthorizationServer";

    /// <summary>The module's database schema.</summary>
    public const string Schema = "oauth";

    /// <summary>The authentication scheme that checks an access token (<c>Authorization: Bearer</c>).</summary>
    public const string AccessTokenScheme = "Moderato.AccessToken";

    /// <summary>Where a client sends the user's browser to connect.</summary>
    public const string AuthorizationPath = "/connect/authorize";

    /// <summary>Where a client gets and refreshes its tokens.</summary>
    public const string TokenPath = "/connect/token";

    /// <summary>Where a client ends its own token (RFC 7009).</summary>
    public const string RevocationPath = "/connect/revoke";

    /// <summary>Where a client without a metadata document registers itself (RFC 7591); open only under
    /// <see cref="McpClientPolicy.All"/>.</summary>
    public const string RegistrationPath = "/connect/register";

    /// <summary>The metadata of the app as protected resource (RFC 9728); the path of an endpoint may follow.</summary>
    public const string ProtectedResourceMetadataPath = "/.well-known/oauth-protected-resource";

    /// <summary>The page of the sign-in bundle for a request to connect that cannot be sent back to the client;
    /// <c>?error=</c> has the OAuth error code.</summary>
    public const string ConnectRefusedPath = "/account/connect-refused";

    internal const string SchemeSelector = "Moderato.AuthorizationServer.Selector";
}
