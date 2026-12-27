using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// The explicit registrations of <c>AddModeratoIdentity</c> (no scanning): store, resolver, role source, role
/// providers, sign-in policies, personas.
/// </summary>
public sealed class ModeratoIdentityBuilder
{
    private readonly CodeRoleProvider _codeRoles = new();
    private bool _hasCodeRoles;

    internal ModeratoIdentityBuilder(IServiceCollection services) => Services = services;

    /// <summary>The services, for registrations the builder has no method for.</summary>
    public IServiceCollection Services { get; }

    /// <summary>The app user store (scoped), e.g. the identity module's. Required.</summary>
    /// <typeparam name="TStore">The store.</typeparam>
    /// <returns>This builder.</returns>
    public ModeratoIdentityBuilder UseAppUserStore<TStore>()
        where TStore : class, IAppUserStore
    {
        Services.Replace(ServiceDescriptor.Scoped<IAppUserStore, TStore>());
        return this;
    }

    /// <summary>App users in memory (<see cref="InMemoryAppUserStore"/>): tests and prototypes only.</summary>
    /// <returns>This builder.</returns>
    public ModeratoIdentityBuilder UseInMemoryAppUserStore()
    {
        Services.Replace(ServiceDescriptor.Singleton<IAppUserStore, InMemoryAppUserStore>());
        return this;
    }

    /// <summary>Resolves the app user of unknown logins (scoped).</summary>
    /// <typeparam name="TResolver">The resolver.</typeparam>
    /// <returns>This builder.</returns>
    public ModeratoIdentityBuilder UseAppUserResolver<TResolver>()
        where TResolver : class, IAppUserResolver
    {
        Services.Replace(ServiceDescriptor.Scoped<IAppUserResolver, TResolver>());
        return this;
    }

    /// <summary>An own role source (scoped); wins over <c>RoleSource:Kind</c>.</summary>
    /// <typeparam name="TSource">The role source.</typeparam>
    /// <returns>This builder.</returns>
    public ModeratoIdentityBuilder UseRoleSource<TSource>()
        where TSource : class, IRoleSource
    {
        Services.Replace(ServiceDescriptor.Scoped<IRoleSource, TSource>());
        return this;
    }

    /// <summary>The identity provider manages the users and their roles (ADR-0062): each first sign-in creates an app
    /// user, each sign-in renews its roles from the claims (<c>claimType</c>, default <c>RoleSource:ClaimType</c>)
    /// through <paramref name="roleMap"/>: claim value → roles; other values grant nothing. A scheme listed in
    /// <c>Schemes</c> keeps its sign-in policy; <c>UseRoleSource&lt;T&gt;()</c> wins over the claims.</summary>
    public ModeratoIdentityBuilder UseProviderManagedUsers(
        IReadOnlyDictionary<string, string[]> roleMap,
        string? claimType = null,
        string scheme = BffDefaults.OpenIdConnectScheme)
    {
        ArgumentNullException.ThrowIfNull(roleMap);
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);
        Services.Configure<ModeratoIdentityOptions>(identity =>
        {
            identity.RoleSource.Kind = RoleSourceKind.Claims;
            identity.RoleSource.ClaimType = claimType ?? identity.RoleSource.ClaimType;
            if (!identity.RoleSource.Schemes.Contains(scheme))
                identity.RoleSource.Schemes.Add(scheme);
            identity.Schemes.TryAdd(scheme, new SignInSchemeOptions { SignIn = SignInPolicyKind.Open });
            foreach (var (value, roles) in roleMap)
                identity.RoleMap[value] = [.. roles];
        });
        return this;
    }

    /// <summary>An own sign-in policy for one sign-in scheme (keyed, scoped); wins over
    /// <c>Schemes:&lt;scheme&gt;:SignIn</c>.</summary>
    /// <typeparam name="TPolicy">The policy.</typeparam>
    /// <param name="scheme">The sign-in scheme.</param>
    /// <returns>This builder.</returns>
    public ModeratoIdentityBuilder UseSignInPolicy<TPolicy>(string scheme)
        where TPolicy : class, ISignInPolicy
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);
        Services.AddKeyedScoped<ISignInPolicy, TPolicy>(scheme);
        return this;
    }

    /// <summary>What happens when a new login of this sign-in scheme has the email address of an existing user of the
    /// tenant. One call per identity provider; there is no default and no choice for all at once.</summary>
    /// <param name="scheme">The sign-in scheme, e.g. <see cref="BffDefaults.OpenIdConnectScheme"/>.</param>
    /// <param name="linking">The proof it takes to link the login. All but <see cref="KnownEmailLinking.Refuse"/> need
    /// <c>AddLoginLinks()</c> of the identity module.</param>
    public ModeratoIdentityBuilder WhenEmailIsKnown(string scheme, KnownEmailLinking linking)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);
        Services.Configure<ModeratoIdentityOptions>(identity => identity.KnownEmail[scheme] = linking);
        return this;
    }

    /// <summary>A role provider next to the configuration (scoped), e.g. database roles.</summary>
    /// <typeparam name="TProvider">The provider.</typeparam>
    /// <returns>This builder.</returns>
    public ModeratoIdentityBuilder AddRoleProvider<TProvider>()
        where TProvider : class, IRoleProvider
    {
        Services.TryAddEnumerable(ServiceDescriptor.Scoped<IRoleProvider, TProvider>());
        return this;
    }

    /// <summary>A role in a class of its own: name, levels and permissions (the Code role provider).</summary>
    /// <typeparam name="TRole">The role.</typeparam>
    /// <returns>This builder.</returns>
    public ModeratoIdentityBuilder AddRole<TRole>()
        where TRole : IStaticRole =>
        AddRole(TRole.Name, TRole.Levels, TRole.Permissions);

    /// <summary>A role and its permissions in code (the Code role provider), e.g. a fixed system role.</summary>
    /// <param name="role">The role.</param>
    /// <param name="permissions">Its permissions, e.g. <c>BankingPermissions.AccountsOpen</c>.</param>
    /// <returns>This builder.</returns>
    public ModeratoIdentityBuilder AddRole(string role, params IEnumerable<string> permissions) =>
        AddRole(role, RoleLevels.None, permissions);

    /// <summary>A role, the levels on which it can be assigned and its permissions, for an app that manages its roles
    /// (<c>ManageRoles</c> of the identity module). For a role of <c>RolePermissions</c>: only the levels.</summary>
    public ModeratoIdentityBuilder AddRole(string role, RoleLevels levels, params IEnumerable<string> permissions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        ArgumentNullException.ThrowIfNull(permissions);
        _codeRoles.Add(role, levels, permissions);
        if (!_hasCodeRoles)
        {
            Services.AddSingleton(_codeRoles);
            Services.AddSingleton<IRoleProvider>(_codeRoles);
            _hasCodeRoles = true;
        }

        return this;
    }

    /// <summary>The <c>persona</c> sign-in scheme for integration tests: personas from <c>Personas:File</c>; only in
    /// <c>Personas:Environments</c> (default Development, Testing), otherwise the host refuses to start.</summary>
    /// <returns>This builder.</returns>
    public ModeratoIdentityBuilder AddPersonaSignIn()
    {
        Services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, PersonaAuthenticationHandler>(
            IdentityDefaults.PersonaScheme,
            _ => { });   // no display name: the sign-in page does not offer it
        Services.TryAddSingleton<PersonaCatalog>();
        Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<ModeratoIdentityOptions>, PersonaEnvironmentValidator>());
        Services.Configure<BffOptions>(bff => bff.AdditionalSignInSchemes.Add(IdentityDefaults.PersonaScheme));
        Services.Configure<AppUserSignInSchemes>(schemes => schemes.Names.Add(IdentityDefaults.PersonaScheme));
        return this;
    }
}
