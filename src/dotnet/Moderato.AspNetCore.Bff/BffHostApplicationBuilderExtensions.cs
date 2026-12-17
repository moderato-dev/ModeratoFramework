using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;

namespace Moderato.AspNetCore.Bff;

/// <summary>Registers the cookie BFF: ASP.NET Core's cookie and OpenID Connect handlers, configured from <c>Moderato:Bff</c>.</summary>
public static class BffHostApplicationBuilderExtensions
{
    private const string AbsoluteExpiryItem = ".moderato.bff.absolute-expiry";
    private static readonly string[] DefaultScopes = ["openid", "profile", "email"];

    /// <summary>
    /// The session cookie becomes the default scheme (authenticate; challenge answers 401, forbid 403, never a redirect); the
    /// OpenID Connect handler (code flow + PKCE, confidential client when <see cref="BffOptions.ClientSecret"/> is set) signs in
    /// only through <c>/bff/login</c>. Then <c>app.UseModeratoBff()</c> after <c>UseAuthentication()</c>, and
    /// <c>app.MapModeratoBff()</c>.
    /// </summary>
    /// <param name="builder">The host builder; options bind from <c>Moderato:Bff</c>.</param>
    /// <param name="configure">Changes after binding, e.g. in tests.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddModeratoBff(this IHostApplicationBuilder builder, Action<BffOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;

        var options = services.AddOptions<BffOptions>().Bind(builder.Configuration.GetSection(BffDefaults.SectionName));
        if (configure is not null) options.Configure(configure);
        options.ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<BffOptions>, BffOptionsValidator>(provider => new BffOptionsValidator(provider.GetRequiredService<IHostEnvironment>())));

        services.AddAuthentication(BffDefaults.CookieScheme)
            .AddCookie(BffDefaults.CookieScheme)
            .AddOpenIdConnect(BffDefaults.OpenIdConnectScheme, _ => { });
        services.AddOptions<CookieAuthenticationOptions>(BffDefaults.CookieScheme).Configure<IOptions<BffOptions>>((cookie, bff) => ConfigureCookie(cookie, bff.Value));
        services.AddOptions<OpenIdConnectOptions>(BffDefaults.OpenIdConnectScheme)
            .Configure<IOptions<BffOptions>, IOptions<TenantResolutionOptions>, IOptions<PermissionOptions>>((oidc, bff, tenancy, permissions) =>
                ConfigureOpenIdConnect(oidc, bff.Value, tenancy.Value.ClaimType, permissions.Value.ClaimType));
        return builder;
    }

    private static void ConfigureCookie(CookieAuthenticationOptions cookie, BffOptions bff)
    {
        cookie.Cookie.Name = bff.CookieName;
        cookie.Cookie.HttpOnly = true;
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.Cookie.SameSite = SameSiteMode.Strict;
        cookie.Cookie.Path = "/";
        cookie.ExpireTimeSpan = bff.IdleTimeout;
        cookie.SlidingExpiration = true;

        cookie.Events.OnRedirectToLogin = context => Status(context.Response, StatusCodes.Status401Unauthorized);
        cookie.Events.OnRedirectToAccessDenied = context => Status(context.Response, StatusCodes.Status403Forbidden);
        cookie.Events.OnSigningIn = context =>
        {
            context.Properties.IsPersistent = false;   // a browser-session cookie; the ticket expires on its own
            var expiry = context.Options.TimeProvider!.GetUtcNow() + bff.AbsoluteLifetime;
            context.Properties.Items[AbsoluteExpiryItem] = expiry.ToString("O", CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        };
        cookie.Events.OnValidatePrincipal = async context =>
        {
            if (context.Properties.Items.TryGetValue(AbsoluteExpiryItem, out var value)
                && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiry)
                && context.Options.TimeProvider!.GetUtcNow() < expiry)
                return;

            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(BffDefaults.CookieScheme);
        };
    }

    private static void ConfigureOpenIdConnect(OpenIdConnectOptions oidc, BffOptions bff, string tenantClaimType, string permissionClaimType)
    {
        var authority = new Uri(bff.Authority);
        oidc.Authority = bff.Authority;
        oidc.RequireHttpsMetadata = !authority.IsLoopback;
        oidc.ClientId = bff.ClientId;
        oidc.ClientSecret = string.IsNullOrEmpty(bff.ClientSecret) ? null : bff.ClientSecret;
        oidc.ResponseType = OpenIdConnectResponseType.Code;
        oidc.UsePkce = true;
        oidc.CallbackPath = BffDefaults.CallbackPath;
        oidc.SignedOutCallbackPath = BffDefaults.SignedOutCallbackPath;
        oidc.SignInScheme = BffDefaults.CookieScheme;
        oidc.SignOutScheme = BffDefaults.CookieScheme;
        oidc.MapInboundClaims = false;
        oidc.SaveTokens = false;
        oidc.GetClaimsFromUserInfoEndpoint = false;
        oidc.Scope.Clear();
        foreach (var scope in DefaultScopes.Concat(bff.AdditionalScopes).Distinct(StringComparer.Ordinal))
            oidc.Scope.Add(scope);
        oidc.TokenValidationParameters.NameClaimType = BffClaims.Name;

        oidc.Events.OnTokenValidated = context =>
        {
            var principal = BffClaims.ToSessionPrincipal(context.Principal!, context.Scheme.Name, bff, tenantClaimType, permissionClaimType);
            if (principal is null)
            {
                context.Fail("The ID token has no 'sub' claim.");
                return Task.CompletedTask;
            }

            context.Principal = principal;
            // Only the ID token, for id_token_hint at logout; no access or refresh token: same-host API calls need none.
            var idToken = context.TokenEndpointResponse?.IdToken ?? context.ProtocolMessage.IdToken;
            if (!string.IsNullOrEmpty(idToken)) context.Properties!.StoreTokens([new AuthenticationToken { Name = "id_token", Value = idToken }]);
            return Task.CompletedTask;
        };
        oidc.Events.OnRedirectToIdentityProviderForSignOut = context =>
        {
            context.ProtocolMessage.ClientId = bff.ClientId;   // Keycloak needs it with post_logout_redirect_uri when there is no id_token_hint
            return Task.CompletedTask;
        };
    }

    private static Task Status(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }
}
