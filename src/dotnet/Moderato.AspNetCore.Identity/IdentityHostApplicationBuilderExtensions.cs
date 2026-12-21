using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.Identity;

/// <summary>Registers the identity building blocks on top of the BFF (ADR-0036).</summary>
public static class IdentityHostApplicationBuilderExtensions
{
    private const string RolesCheckedItem = ".moderato.identity.roles-checked";

    /// <summary>
    /// Every BFF sign-in (OpenID Connect, persona) becomes a login of an app user: the session's <c>sub</c> is the app
    /// user id, its permissions come from the role source + role providers, re-checked per <c>RoleRefresh</c>. Call
    /// after <c>AddModeratoBff()</c>; options bind from <c>Moderato:Identity</c>.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">The explicit registrations; <c>UseAppUserStore&lt;T&gt;()</c> (or the in-memory store)
    /// is required.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="InvalidOperationException">No app user store is registered.</exception>
    public static IHostApplicationBuilder AddModeratoIdentity(
        this IHostApplicationBuilder builder,
        Action<ModeratoIdentityBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;
        services.AddOptions<ModeratoIdentityOptions>().Bind(
            builder.Configuration.GetSection(IdentityDefaults.SectionName)).ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<ModeratoIdentityOptions>, ModeratoIdentityOptionsValidator>());

        configure?.Invoke(new ModeratoIdentityBuilder(services));
        if (services.All(service => service.ServiceType != typeof(IAppUserStore)))
            throw new InvalidOperationException(
                "AddModeratoIdentity needs an app user store: UseAppUserStore<T>() (the identity module) or "
                + "UseInMemoryAppUserStore() (tests).");

        services.TryAddSingleton(TimeProvider.System);
        services.AddStronglyTypedValues(IdentityStronglyTypedValues.Catalog);
        services.TryAddScoped<IRoleSource>(provider =>
            provider.GetRequiredService<IOptions<ModeratoIdentityOptions>>().Value.RoleSource.Kind
                == RoleSourceKind.Claims
                ? ActivatorUtilities.CreateInstance<ClaimsRoleSource>(provider)
                : ActivatorUtilities.CreateInstance<DatabaseRoleSource>(provider));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IRoleProvider, ConfigurationRoleProvider>());
        services.TryAddScoped<AppUserSignIn>();
        services.Configure<AppUserSignInSchemes>(schemes => schemes.Names.Add(BffDefaults.OpenIdConnectScheme));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<ModeratoIdentityOptions>, AppUserSignInSchemesValidator>());

        services.AddOptions<OpenIdConnectOptions>(BffDefaults.OpenIdConnectScheme).PostConfigure(
            WrapOpenIdConnectSignIn);
        services.AddOptions<CookieAuthenticationOptions>(BffDefaults.CookieScheme)
            .PostConfigure<IOptionsMonitor<ModeratoIdentityOptions>>(
                (cookie, identity) => WrapCookieValidation(cookie, identity));
        return builder;
    }

    /// <summary>
    /// After the BFF's mapping (name, e-mail, tenant, session id): the login's app user becomes <c>sub</c>, its
    /// permissions the session's.
    /// </summary>
    private static void WrapOpenIdConnectSignIn(OpenIdConnectOptions oidc)
    {
        var bffMapping = oidc.Events.OnTokenValidated;
        oidc.Events.OnTokenValidated = async context =>
        {
            var idToken = context.Principal!;
            await bffMapping(context);
            if (context.Result is not null || context.Principal is null)
                return;

            var scheme = context.Scheme.Name;
            var subject = idToken.FindFirst("sub")!;
            var issuer = idToken.FindFirst("iss")?.Value ?? subject.Issuer;
            // Entra ID: the object id is stable across apps; its sub is pairwise per app.
            var login = new UserLoginInfo(
                $"{scheme}|{issuer}",
                idToken.FindFirst("oid")?.Value ?? subject.Value,
                context.Scheme.DisplayName);
            var displayName = context.Principal.Identity?.Name ?? login.ProviderKey;

            var appUsers = context.HttpContext.RequestServices.GetRequiredService<AppUserSignIn>();
            if (await appUsers.SignInAsync(
                scheme,
                login,
                displayName,
                idToken,
                null,
                context.HttpContext.RequestAborted) is not { } signedIn)
            {
                context.HandleResponse();
                await IdentityProblems.RefuseAsync(context.HttpContext);
                return;
            }

            context.Principal = appUsers.SessionFor(context.Principal, signedIn);
            AppUserSignIn.Mark(context.Properties!);
        };
    }

    /// <summary>
    /// Role refresh through cookie re-validation (like Identity's security stamp), after the BFF's absolute-lifetime
    /// check.
    /// </summary>
    private static void WrapCookieValidation(
        CookieAuthenticationOptions cookie,
        IOptionsMonitor<ModeratoIdentityOptions> identity)
    {
        var bffSigningIn = cookie.Events.OnSigningIn;
        cookie.Events.OnSigningIn = async context =>
        {
            if (!context.Properties.Items.Remove(AppUserSignIn.SignedInItem))
                throw new InvalidOperationException(
                    "A BFF session must be an app user's: sign in through AppUserSignIn (OpenID Connect, persona), not "
                    + "straight into the cookie.");

            await bffSigningIn(context);
            context.Properties.Items[RolesCheckedItem] = context.Options.TimeProvider!.GetUtcNow().ToString(
                "O",
                CultureInfo.InvariantCulture);
        };

        var bffValidation = cookie.Events.OnValidatePrincipal;
        cookie.Events.OnValidatePrincipal = async context =>
        {
            await bffValidation(context);
            if (context.Principal is null)
                return;

            var options = identity.CurrentValue;
            var now = context.Options.TimeProvider!.GetUtcNow();
            if (options.RoleRefresh == RoleRefreshMode.Interval
                && context.Properties.Items.TryGetValue(RolesCheckedItem, out var value)
                && DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var checkedAt)
                && now - checkedAt < options.RoleRefreshInterval)
                return;

            var appUsers = context.HttpContext.RequestServices.GetRequiredService<AppUserSignIn>();
            if (await appUsers.RefreshAsync(
                context.Principal,
                context.HttpContext.RequestAborted) is not ClaimsPrincipal refreshed)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(BffDefaults.CookieScheme);
                return;
            }

            // EveryRequest renews the cookie only when the session changed; Interval also to store when the roles were
            // checked.
            if (options.RoleRefresh == RoleRefreshMode.EveryRequest && SessionClaims.AreSame(
                context.Principal,
                refreshed))
                return;

            context.ReplacePrincipal(refreshed);
            context.Properties.Items[RolesCheckedItem] = now.ToString("O", CultureInfo.InvariantCulture);
            context.ShouldRenew = true;
        };
    }
}
