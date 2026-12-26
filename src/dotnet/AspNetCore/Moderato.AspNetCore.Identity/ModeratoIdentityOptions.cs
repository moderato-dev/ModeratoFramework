using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity;

/// <summary>The identity building blocks (section <c>Moderato:Identity</c>, ADR-0036). Validated at start.</summary>
public sealed class ModeratoIdentityOptions
{
    /// <summary>
    /// Per sign-in scheme (by authentication scheme name): who may sign in. Unlisted:
    /// <see cref="SignInPolicyKind.InviteOnly"/>; <c>persona</c>: <see cref="SignInPolicyKind.Open"/>.
    /// </summary>
    public IDictionary<string, SignInSchemeOptions> Schemes { get; } =
        new Dictionary<string, SignInSchemeOptions>(StringComparer.Ordinal);

    /// <summary>Per sign-in scheme: what happens when a new login has the email address of an existing user of the
    /// tenant. No default: an app that stores its users does not start until it chose for each identity
    /// provider.</summary>
    public IDictionary<string, KnownEmailLinking> KnownEmail { get; } =
        new Dictionary<string, KnownEmailLinking>(StringComparer.Ordinal);

    /// <summary>The one role source of the app/environment.</summary>
    public RoleSourceOptions RoleSource { get; } = new();

    /// <summary>
    /// External role claim value → Moderato roles (<c>"bank-teller": ["teller"]</c>), for
    /// <see cref="ClaimsRoleSource"/>. Unmapped values grant nothing.
    /// </summary>
    public IDictionary<string, IList<string>> RoleMap { get; } =
        new Dictionary<string, IList<string>>(StringComparer.Ordinal);

    /// <summary>External claim type and value → a Moderato role, next to <see cref="RoleMap"/>: for claims of several
    /// types, such as Entra ID groups and app roles.</summary>
    public IList<ClaimMapping> ClaimMappings { get; } = [];

    /// <summary>
    /// Role → permissions, the Configuration role provider (<c>"teller": ["banking.accounts.open"]</c>). Unmapped roles
    /// grant nothing.
    /// </summary>
    public IDictionary<string, IList<string>> RolePermissions { get; } =
        new Dictionary<string, IList<string>>(StringComparer.Ordinal);

    /// <summary>
    /// When the session's roles and permissions are re-checked against the role source. Default
    /// <see cref="RoleRefreshMode.Interval"/>.
    /// </summary>
    public RoleRefreshMode RoleRefresh { get; set; } = RoleRefreshMode.Interval;

    /// <summary>The interval of <see cref="RoleRefreshMode.Interval"/>. Default 15 minutes.</summary>
    public TimeSpan RoleRefreshInterval { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>The persona sign-in (<c>AddPersonaSignIn()</c>).</summary>
    public PersonaOptions Personas { get; } = new();

    internal SignInSchemeOptions SchemeOptions(string scheme) =>
        Schemes.TryGetValue(scheme, out var options) ? options
        : new SignInSchemeOptions
        {
            SignIn = scheme == IdentityDefaults.PersonaScheme
            ? SignInPolicyKind.Open
            : SignInPolicyKind.InviteOnly
        };
}

/// <summary>One claim that gives a role (<c>Moderato:Identity:ClaimMappings</c>).</summary>
public sealed class ClaimMapping
{
    /// <summary>The claim type, e.g. <c>groups</c>.</summary>
    public string ClaimType { get; set; } = "";

    /// <summary>The claim value, compared exactly, e.g. the object id of the group.</summary>
    public string Value { get; set; } = "";

    /// <summary>The role it gives.</summary>
    public string Role { get; set; } = "";
}

/// <summary>One sign-in scheme's sign-in policy (<c>Moderato:Identity:Schemes:&lt;scheme&gt;</c>).</summary>
public sealed class SignInSchemeOptions
{
    /// <summary>Who may sign in for the first time. Default <see cref="SignInPolicyKind.InviteOnly"/>.</summary>
    public SignInPolicyKind SignIn { get; set; } = SignInPolicyKind.InviteOnly;

    /// <summary>The roles of an app user that <see cref="SignInPolicyKind.Open"/> creates.</summary>
    public IList<string> DefaultRoles { get; } = [];
}

/// <summary>
/// The role source (<c>Moderato:Identity:RoleSource</c>); <c>UseRoleSource&lt;T&gt;()</c> in code wins over
/// <see cref="Kind"/>.
/// </summary>
public sealed class RoleSourceOptions
{
    /// <summary>The built-in role source. Default <see cref="RoleSourceKind.Database"/>.</summary>
    public RoleSourceKind Kind { get; set; } = RoleSourceKind.Database;

    /// <summary>
    /// <see cref="RoleSourceKind.Claims"/>: the claim with the external roles. Default <c>roles</c> (Entra ID app
    /// roles).
    /// </summary>
    public string ClaimType { get; set; } = "roles";

    /// <summary>
    /// <see cref="RoleSourceKind.Claims"/>: the sign-in schemes whose claims count; claims of other schemes are
    /// ignored.
    /// </summary>
    public IList<string> Schemes { get; } = [];
}

/// <summary>The built-in role sources.</summary>
public enum RoleSourceKind
{
    /// <summary><see cref="DatabaseRoleSource"/>: roles managed in the app.</summary>
    Database,

    /// <summary>
    /// <see cref="ClaimsRoleSource"/>: roles from the identity provider's claims, copied at each sign-in.
    /// </summary>
    Claims,
}

/// <summary>When the session's roles are re-checked (cookie re-validation, like Identity's security stamp).</summary>
public enum RoleRefreshMode
{
    /// <summary>At sign-in and every <see cref="ModeratoIdentityOptions.RoleRefreshInterval"/>.</summary>
    Interval,

    /// <summary>On every request.</summary>
    EveryRequest,
}

/// <summary>The persona sign-in (<c>Moderato:Identity:Personas</c>): test environments only.</summary>
public sealed class PersonaOptions
{
    /// <summary>
    /// The environments that allow persona sign-in; empty: <c>Development</c> and <c>Testing</c>. In any other
    /// environment the host refuses to start.
    /// </summary>
    public IList<string> Environments { get; } = [];

    /// <summary>
    /// The personas file, relative to the content root: a JSON array of <c>{ "id", "name", "tenant", "tenantId",
    /// "roles": [], "email" }</c>. Default <c>personas.json</c>.
    /// </summary>
    public string File { get; set; } = "personas.json";

    internal IEnumerable<string> AllowedEnvironments =>
        Environments.Count > 0 ? Environments : [Microsoft.Extensions.Hosting.Environments.Development, "Testing"];
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class ModeratoIdentityOptionsValidator : IValidateOptions<ModeratoIdentityOptions>
{
    public ValidateOptionsResult Validate(string? name, ModeratoIdentityOptions options)
    {
        var failures = new List<string>();
        if (options.RoleRefreshInterval <= TimeSpan.Zero)
            failures.Add($"{IdentityDefaults.SectionName}:RoleRefreshInterval must be positive.");
        if (string.IsNullOrWhiteSpace(options.RoleSource.ClaimType))
            failures.Add($"{IdentityDefaults.SectionName}:RoleSource:ClaimType is required.");
        if (options.RoleSource.Kind == RoleSourceKind.Claims && options.RoleSource.Schemes.Count == 0)
            failures.Add(
                $"{IdentityDefaults.SectionName}:RoleSource:Schemes must list the sign-in schemes whose claims count.");
        failures.AddRange(options.ClaimMappings.Index()
            .Where(mapping => string.IsNullOrWhiteSpace(mapping.Item.ClaimType)
                || string.IsNullOrWhiteSpace(mapping.Item.Value)
                || string.IsNullOrWhiteSpace(mapping.Item.Role))
            .Select(mapping => $"{IdentityDefaults.SectionName}:ClaimMappings:{mapping.Index} needs ClaimType, Value "
                + "and Role."));
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}

// Never in Production, whatever the configuration says.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class PersonaEnvironmentValidator(
    IHostEnvironment environment
) : IValidateOptions<ModeratoIdentityOptions>
{
    public ValidateOptionsResult Validate(string? name, ModeratoIdentityOptions options)
    {
        if (environment.IsProduction())
            return ValidateOptionsResult.Fail(
                "Persona sign-in is registered, but the environment is Production: personas never sign in there "
                + "(remove AddPersonaSignIn()).");

        return options.Personas.AllowedEnvironments.Contains(
            environment.EnvironmentName,
            StringComparer.OrdinalIgnoreCase)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail("Persona sign-in is registered, but "
                + $"{IdentityDefaults.SectionName}:Personas:Environments "
                + $"({string.Join(", ", options.Personas.AllowedEnvironments)}) does not allow the environment "
                    + $"'{environment.EnvironmentName}'.");
    }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by the options system.")]
internal sealed class AppUserSignInSchemes
{
    public HashSet<string> Names { get; } = new(StringComparer.Ordinal);
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class AppUserSignInSchemesValidator(
    IOptions<BffOptions> bff,
    IOptions<AppUserSignInSchemes> schemes
) : IValidateOptions<ModeratoIdentityOptions>
{
    public ValidateOptionsResult Validate(string? name, ModeratoIdentityOptions options)
    {
        var unwrapped =
            bff.Value.AdditionalSignInSchemes.Where(scheme => !schemes.Value.Names.Contains(scheme)).ToList();
        return unwrapped.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"Moderato:Bff additional sign-in schemes {string.Join(", ", unwrapped)} do "
                + "not go through the app users "
                + "(sign-in policy, sub = app user id): with AddModeratoIdentity every sign-in scheme must (OpenID "
                    + "Connect, persona).");
    }
}
