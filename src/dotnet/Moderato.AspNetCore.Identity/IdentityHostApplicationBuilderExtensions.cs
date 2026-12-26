using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.Identity;

/// <summary>Registers the identity building blocks on top of the BFF (ADR-0036).</summary>
public static class IdentityHostApplicationBuilderExtensions
{
    private const string RolesCheckedItem = ".moderato.identity.roles-checked";

    /// <summary>Every BFF sign-in (OpenID Connect, persona) becomes a login of an app user: the session's <c>sub</c> is
    /// the app user id, its permissions come from the role source + role providers, re-checked per <c>RoleRefresh</c>.
    /// Call after <c>AddModeratoBff()</c>; options bind from <c>Moderato:Identity</c>.</summary>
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
                "AddModeratoIdentity needs an app user store: add the identity module first (AddIdentityModule), "
                + "or choose UseAppUserStore<T>() or UseInMemoryAppUserStore() (tests).");

        services.TryAddSingleton(TimeProvider.System);
        services.AddStronglyTypedValues(IdentityStronglyTypedValues.Catalog);
        services.TryAddScoped<IRoleSource>(provider =>
            provider.GetRequiredService<IOptions<ModeratoIdentityOptions>>().Value.RoleSource.Kind
                == RoleSourceKind.Claims
                ? ActivatorUtilities.CreateInstance<ClaimsRoleSource>(provider)
                : ActivatorUtilities.CreateInstance<DatabaseRoleSource>(provider));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IRoleProvider, ConfigurationRoleProvider>());
        services.TryAddSingleton<IStaticRoles>(provider => new StaticRoles(
            provider.GetServices<CodeRoleProvider>(),
            provider.GetRequiredService<IOptionsMonitor<ModeratoIdentityOptions>>()));
        services.TryAddScoped<IRolePermissions, RolePermissions>();
        if (services.All(service => service.ImplementationType != typeof(InMemoryAppUserStore)))
        {
            services.TryAddEnumerable(
                ServiceDescriptor.Singleton<IValidateOptions<ModeratoIdentityOptions>, KnownEmailValidator>());
        }

        services.TryAddScoped<KnownEmails>();
        services.TryAddSingleton(provider => new PendingLoginStore(
            BffHostApplicationBuilderExtensions.SessionCache(provider),
            provider.GetRequiredService<IDataProtectionProvider>(),
            provider.GetRequiredService<IOptions<BffOptions>>().Value));
        services.TryAddSingleton<LoginLinks>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBffEndpoints, OtherLogins>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReturnStep, LinkLoginStep>());
        services.TryAddScoped<AppUserSignIn>();
        services.TryAddScoped<IAppUserPermissions>(provider => provider.GetRequiredService<AppUserSignIn>());
        services.TryAddSingleton<AppUserSessions>();
        services.TryAddSingleton<ITenantMembership, AppUserTenantMembership>();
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

    // After the BFF's own mapping, which sets the name, e-mail, tenant and session id.
    private static void WrapOpenIdConnectSignIn(OpenIdConnectOptions oidc)
    {
        var bffMapping = oidc.Events.OnTokenValidated;
        oidc.Events.OnTokenValidated = async context =>
        {
            var idToken = context.Principal!;
            if (await OtherLogins.TryHandleAsync(context, idToken))
                return;

            var invitation = InvitationSignIn.TakeFrom(context.Properties);
            InvitationClaim.Set(idToken, invitation);
            await bffMapping(context);
            if (context.Result is not null || context.Principal is null)
            {
                // Not a member of the tenant: the page of the invitation says why.
                if (invitation is not null && context.Result is { Handled: true })
                    context.Response.Redirect(await InTenantAsync(context, InvitationSignIn.RefusedPath));
                return;
            }

            var scheme = context.Scheme.Name;
            var login = OpenIdConnectLogin.Of(idToken, scheme, context.Scheme.DisplayName)!;
            var displayName = context.Principal.Identity?.Name ?? login.ProviderKey;

            var appUsers = context.HttpContext.RequestServices.GetRequiredService<AppUserSessions>();
            var outcome = await appUsers.SignInAsync(
                context.Principal,
                scheme,
                login,
                displayName,
                idToken,
                null,
                context.HttpContext.RequestAborted);
            if (outcome.Question is { } question)
            {
                var links = context.HttpContext.RequestServices.GetRequiredService<LoginLinks>();
                context.Response.Redirect(await links.AskAsync(
                    context.HttpContext,
                    new AuthenticationTicket(context.Principal, context.Properties, scheme),
                    idToken,
                    login,
                    displayName,
                    question));
                context.HandleResponse();
                return;
            }

            if (outcome.Session is not { } session)
            {
                context.Response.Redirect(
                    await InTenantAsync(
                        context,
                        outcome.IsEmailKnown ? BffDefaults.EmailKnownPath
                        : invitation is null ? BffDefaults.SignInRefusedPath
                        : InvitationSignIn.RefusedPath));
                context.HandleResponse();
                return;
            }

            context.Principal = session;
            AppUserSignIn.Mark(context.Properties!);
        };

        var bffDenied = oidc.Events.OnAccessDenied;
        oidc.Events.OnAccessDenied = async context =>
        {
            if (!await OtherLogins.TryCancelAsync(context))
                await bffDenied(context);
        };
    }

    // The page of the tenant the user asked for: "try again" stays there.
    private static ValueTask<string> InTenantAsync(TokenValidatedContext context, string page)
    {
        string? requested = null;
        return context.Properties?.Items.TryGetValue(BffDefaults.RequestedTenantItem, out requested) == true
            && TenantId.TryParse(requested, null, out var tenant)
            && context.HttpContext.RequestServices.GetService<TenantLinks>() is { } links
                ? links.PathOfAsync(tenant, page, context.HttpContext.RequestAborted)
                : ValueTask.FromResult(page);
    }

    // After the BFF's absolute-lifetime check.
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
            var rechecked = context.HttpContext.Features.Get<RecheckedSignIn>()?.SignIn;
            if (rechecked is null
                && options.RoleRefresh == RoleRefreshMode.Interval
                && context.Properties.Items.TryGetValue(RolesCheckedItem, out var value)
                && DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var checkedAt)
                && now - checkedAt < options.RoleRefreshInterval)
                return;

            var appUsers = context.HttpContext.RequestServices.GetRequiredService<AppUserSessions>();
            if (await appUsers.RefreshAsync(
                context.Principal,
                rechecked,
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
