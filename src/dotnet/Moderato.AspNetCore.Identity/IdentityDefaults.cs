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
    /// <summary>403: the sign-in policy refused the login, or the app user is disabled.</summary>
    public const string SignInRefused = "identity.sign-in-refused";

    /// <summary>400: <c>/bff/login?scheme=persona</c> names no persona of <c>personas.json</c>.</summary>
    public const string UnknownPersona = "identity.unknown-persona";
}
