namespace Moderato.AspNetCore.Identity;

/// <summary>Names of the identity building blocks.</summary>
public static class IdentityDefaults
{
    /// <summary>The configuration section of <see cref="ModeratoIdentityOptions"/>.</summary>
    public const string SectionName = "Moderato:Identity";

    /// <summary>The persona sign-in scheme and its logins' provider (test environments only).</summary>
    public const string PersonaScheme = "persona";

    /// <summary>The query parameter of <c>/bff/login?scheme=persona</c> with the persona id.</summary>
    public const string PersonaQueryParameter = "persona";
}

/// <summary>The <c>code</c> of the identity building blocks' problems (RFC 9457).</summary>
public static class IdentityProblemCodes
{
    /// <summary>403 of a persona sign-in: the sign-in policy refused the login, the app user is disabled, or the tenant
    /// is not known or not the user's. An OpenID Connect sign-in goes to <c>/sign-in-refused</c> instead.</summary>
    public const string SignInRefused = "identity.sign-in-refused";

    /// <summary>400: <c>/bff/login?scheme=persona</c> names no persona of <c>personas.json</c>.</summary>
    public const string UnknownPersona = "identity.unknown-persona";

    /// <summary>400: the code of the mail is wrong or too old.</summary>
    public const string LoginCodeWrong = "identity.login-code-wrong";

    /// <summary>429: too many codes were asked or tried for this user; <c>Retry-After</c> says when it can go
    /// on.</summary>
    public const string LoginCodeLimited = "identity.login-code-limited";

    /// <summary>409: the two users cannot become one: one of them is blocked, has a password of this app, or together
    /// they have too many roles.</summary>
    public const string MergeRefused = "identity.merge-refused";
}
