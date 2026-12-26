using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.HttpSys;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Localization;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.AspNetCore.Bff;

/// <summary>
/// Registers the cookie BFF: ASP.NET Core's cookie and OpenID Connect handlers, configured from <c>Moderato:Bff</c>.
/// </summary>
public static class BffHostApplicationBuilderExtensions
{
    private static readonly TimeSpan ShortestTime = TimeSpan.FromMinutes(1);
    private static readonly string[] DefaultScopes = ["openid", "profile", "email"];

    /// <summary>Makes the session cookie the default scheme (401 and 403, never a redirect); OpenID Connect signs in
    /// only through <c>/bff/login</c>. <c>UseModerato()</c> adds the middleware, the endpoints and the CSRF check.
    /// Options bind from <c>Moderato:Bff</c>; <paramref name="configure"/> runs after binding.
    /// <paramref name="session"/>: the app's defaults; configuration, platform and tenant go over them.</summary>
    public static IHostApplicationBuilder AddModeratoBff(
        this IHostApplicationBuilder builder,
        Action<BffOptions>? configure = null,
        Action<BffSessionSettings>? session = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;

        var options = services.AddOptions<BffOptions>().Bind(builder.Configuration.GetSection(BffDefaults.SectionName));
        if (configure is not null)
            options.Configure(configure);
        options.ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<BffOptions>, BffOptionsValidator>(
                provider => new BffOptionsValidator(
                    provider.GetRequiredService<IHostEnvironment>(),
                    provider.GetRequiredService<IAuthenticationSchemeProvider>())));

        services.Configure<WorkOriginOptions>(origin => origin.SessionIdClaimType ??= BffDefaults.SessionIdClaimType);
        AddSessionSettings(services, session);
        AddCookie(services);
        services.TryAddSingleton<SignInRequirements>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IAuthorizationHandler, AccessTokenRequirementHandler>());
        services.TryAddSingleton<ISignInPipeline, BffSignInPipeline>();
        AddOpenIdConnectWhenOn(services);
        services.TryAddSingleton(_ => new InMemorySessionCache());
        services.TryAddSingleton(provider => new BffTicketStore(
            SessionCache(provider),
            provider.GetRequiredService<IDataProtectionProvider>(),
            provider.GetRequiredService<IOptionsMonitor<BffSessionSettings>>(),
            provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton(provider => new ProviderSessionStore(
            SessionCache(provider),
            provider.GetRequiredService<IDataProtectionProvider>(),
            provider.GetRequiredService<IOptionsMonitor<BffSessionSettings>>(),
            provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<BffCookieManager>();
        services.TryAddSingleton<OpenIdConnectRecheck>();
        services.TryAddSingleton<WindowsRecheck>();
        services.TryAddSingleton<SignInRecheck>();
        services.Configure<ModeratoLocalizationOptions>(
            localization => localization.AddFrameworkResources(typeof(BffProblemCodes).Assembly));
        services.TryAddSingleton(provider => new SignInFlowStore(
            SessionCache(provider),
            provider.GetRequiredService<IDataProtectionProvider>(),
            provider.GetRequiredService<IOptions<BffOptions>>().Value,
            provider.GetRequiredService<TimeProvider>()));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<BffOptions>, BffSessionStoreValidator>(
                provider => new BffSessionStoreValidator(provider, provider.GetRequiredService<IHostEnvironment>())));
        services.AddOptions<CookieAuthenticationOptions>(BffDefaults.CookieScheme)
            .Configure<
                IOptions<BffOptions>,
                BffTicketStore,
                IOptions<TenantResolutionOptions>,
                IOptions<PermissionOptions>,
                BffCookieManager>((
                cookie,
                bff,
                store,
                tenancy,
                permissions,
                cookieManager) =>
        {
            ConfigureCookie(cookie, bff.Value, permissions.Value.ClaimType);
            cookie.Events.OnSignedIn = async context =>
            {
                if (context.HttpContext.Items[BffTicketStore.ReplacedSessionsItem] is IReadOnlyList<string> replaced)
                    await KeptSessions.EndAsync(context.HttpContext, replaced);
                await RememberedUser.RememberAsync(context.HttpContext, context.Principal!);
                await BffSecurityEvents.SignedInAsync(
                    context.HttpContext,
                    context.Principal!,
                    tenancy.Value.ClaimType);
            };
            cookie.SessionStore = store;
            cookie.CookieManager = cookieManager;
        });
        services.AddOptions<OpenIdConnectOptions>(BffDefaults.OpenIdConnectScheme)
            .Configure<IOptions<BffOptions>, IOptions<TenantResolutionOptions>, IOptions<PermissionOptions>>((
                oidc,
                bff,
                tenancy,
                permissions) =>
                ConfigureOpenIdConnect(oidc, bff.Value, tenancy.Value.ClaimType, permissions.Value.ClaimType));
        return builder;
    }

    /// <summary>Adds the <c>windows</c> sign-in scheme (ADR-0036): Negotiate, challenged once at
    /// <c>/bff/login?scheme=windows</c>. Windows hosts only; IIS needs Anonymous authentication enabled, HTTP.sys
    /// <c>AllowAnonymous = true</c>. Without <see cref="BffOptions.Authority"/> it is the only sign-in
    /// scheme.</summary>
    /// <param name="builder">The host builder, after <see cref="AddModeratoBff"/>.</param>
    public static IHostApplicationBuilder AddModeratoBffWindowsSignIn(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;
        services.AddAuthentication().AddNegotiate(BffDefaults.WindowsScheme, "Windows", _ => { });
        services.Configure<BffOptions>(bff =>
        {
            if (!bff.AdditionalSignInSchemes.Contains(BffDefaults.WindowsScheme))
                bff.AdditionalSignInSchemes.Add(BffDefaults.WindowsScheme);
        });
        if (OperatingSystem.IsWindows())
            services.TryAddSingleton<IWindowsDirectory, ActiveDirectory>();
        // Windows authentication only at /bff/login (ADR-0036): IIS and HTTP.sys would otherwise put the Windows user
        // on every request, the session cookie aside. Kestrel ignores these options.
        services.Configure<IISServerOptions>(iis => iis.AutomaticAuthentication = false);
        services.Configure<IISOptions>(iis => iis.AutomaticAuthentication = false);
        services.Configure<HttpSysOptions>(httpSys => httpSys.Authentication.AutomaticAuthentication = false);
        return builder;
    }

    /// <summary>Adds the <c>local</c> sign-in scheme (ADR-0036): ASP.NET Core Identity accounts sign in at
    /// <c>/account</c>. Register Identity, its store and its token providers first; its own cookies are never used.
    /// Without <see cref="BffOptions.Authority"/> it is the only sign-in scheme.</summary>
    /// <typeparam name="TUser">The Identity user, e.g. the identity module's <c>IdentityModuleUser</c>.</typeparam>
    /// <param name="builder">The host builder, after <see cref="AddModeratoBff"/>.</param>
    public static IHostApplicationBuilder AddModeratoBffLocalSignIn<TUser>(this IHostApplicationBuilder builder)
        where TUser : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, LocalSignInHandler>(
            BffDefaults.LocalScheme,
            "Local account",
            _ => { });
        services.TryAddSingleton<LocalSignInRateLimiter>();
        services.TryAddScoped<LocalSignIn, LocalSignIn<TUser>>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISignInStep, ChangePasswordStep>());
        services.Configure<BffOptions>(bff =>
        {
            if (!bff.AdditionalSignInSchemes.Contains(BffDefaults.LocalScheme))
                bff.AdditionalSignInSchemes.Add(BffDefaults.LocalScheme);
        });
        return builder;
    }

    private static void AddSessionSettings(IServiceCollection services, Action<BffSessionSettings>? choose)
    {
        // Before AddSettings: configuration goes over the choice in code. For every tenant too, hence ConfigureAll.
        if (choose is not null)
            services.ConfigureAll(choose);
        services.AddPermissions(BffPermissions.All);
        services.AddSettings<BffSessionSettings>(BffSessionSettings.Section, session => session
            .Setting(s => s.IdleTimeout, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.AbsoluteLifetime, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.RecheckInterval, SettingLayer.Platform, SettingLayer.Tenant)
            .Setting(s => s.LockAfter, SettingLayer.Platform, SettingLayer.Tenant)
            .Limit(s => s.IdleTimeout, SettingLimit.AtLeast(ShortestTime))
            .Limit(s => s.AbsoluteLifetime, SettingLimit.AtLeast(ShortestTime))
            .Limit(s => s.RecheckInterval, SettingLimit.AtLeast(ShortestTime))
            .Limit(s => s.LockAfter, SettingLimit.AtLeast(TimeSpan.Zero))
            .OnlyLoweredByTenants(s => s.IdleTimeout)
            .OnlyLoweredByTenants(s => s.AbsoluteLifetime)
            .OnlyLoweredByTenants(s => s.RecheckInterval)
            .ChangedWith(SettingLayer.Platform, BffPermissions.SettingsManagePlatform)
            .ChangedWith(SettingLayer.Tenant, BffPermissions.SettingsManageTenant))
            .Validate(
                s => s.LockAfter == TimeSpan.Zero || s.LockAfter >= ShortestTime,
                $"{BffSessionSettings.Section}:{nameof(BffSessionSettings.LockAfter)} is at least a minute, or zero "
                + "for no lock.");
    }

    // AddCookie() with the handler of the BFF.
    private static void AddCookie(IServiceCollection services)
    {
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<
                IPostConfigureOptions<CookieAuthenticationOptions>,
                PostConfigureCookieAuthenticationOptions>());
        services.AddAuthentication(BffDefaults.CookieScheme)
            .AddScheme<CookieAuthenticationOptions, BffCookieHandler>(BffDefaults.CookieScheme, _ => { });
    }

    // The scheme is added only with an Authority: the middleware creates every remote handler on every request, and an
    // unconfigured one throws. Reads unvalidated settings: the build-time OpenAPI run skips validation.
    private static void AddOpenIdConnectWhenOn(IServiceCollection services)
    {
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<
                IPostConfigureOptions<OpenIdConnectOptions>,
                OpenIdConnectPostConfigureOptions>());
        services.TryAddTransient<OpenIdConnectHandler>();
        services.AddOptions<OpenIdConnectOptions>(BffDefaults.OpenIdConnectScheme).Validate(oidc =>
        {
            oidc.Validate(BffDefaults.OpenIdConnectScheme);
            return true;
        });
        services.AddOptions<AuthenticationOptions>()
            .Configure<IEnumerable<IConfigureOptions<BffOptions>>, IEnumerable<IPostConfigureOptions<BffOptions>>>(
            (authentication, setups, postConfigures) =>
            {
                var bff = new OptionsFactory<BffOptions>(setups, postConfigures).Create(Options.DefaultName);
                if (bff.HasOpenIdConnect)
                    authentication.AddScheme<OpenIdConnectHandler>(
                        BffDefaults.OpenIdConnectScheme,
                        string.IsNullOrWhiteSpace(bff.AuthorityDisplayName)
                            ? OpenIdConnectDefaults.DisplayName
                            : bff.AuthorityDisplayName);
            });
    }

    internal static IDistributedCache SessionCache(IServiceProvider provider) =>
        provider.GetKeyedService<IDistributedCache>(BffDefaults.SessionStoreKey)
        ?? provider.GetRequiredService<InMemorySessionCache>().Cache;

    private static void ConfigureCookie(
        CookieAuthenticationOptions cookie,
        BffOptions bff,
        string permissionClaimType)
    {
        cookie.Cookie.Name = bff.CookieName;
        cookie.Cookie.HttpOnly = true;
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.Cookie.SameSite = SameSiteMode.Strict;
        cookie.Cookie.Path = "/";
        cookie.SlidingExpiration = true;

        cookie.Events.OnRedirectToLogin = context => Status(context.Response, StatusCodes.Status401Unauthorized);
        cookie.Events.OnRedirectToAccessDenied = context => Status(context.Response, StatusCodes.Status403Forbidden);
        cookie.Events.OnSigningIn = async context =>
        {
            var now = context.Options.TimeProvider!.GetUtcNow();
            var settings = SessionLifetime.SettingsOf(context.HttpContext, context.Principal!);
            SessionLifetime.Start(context.Properties, settings, now);
            await ProviderSessions.StartAsync(context.HttpContext, context.Principal!, context.Properties, now);
            await KeptSessions.StartAsync(
                context.HttpContext,
                context.Principal!,
                context.Properties,
                SessionLifetime.EndOf(context.Properties, settings, now));
        };
        cookie.Events.OnValidatePrincipal = async context =>
        {
            var now = context.Options.TimeProvider!.GetUtcNow();
            var settings = SessionLifetime.SettingsOf(context.HttpContext, context.Principal!);
            if (!SessionLifetime.IsOver(context.Properties, settings, now)
                && !await TenantPages.IsSuspendedAsync(context.HttpContext, context.Principal)
                && !await ProviderSessions.IsEndedAsync(context.HttpContext, context.Properties)
                && !await KeptSessions.IsEndedAsync(
                    context.HttpContext,
                    context.Principal!,
                    context.Properties,
                    SessionLifetime.EndOf(context.Properties, settings, now))
                && await IsStillAcceptedAsync(context, settings, bff, permissionClaimType))
                return;

            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(BffDefaults.CookieScheme);
        };
    }

    // Asks the provider or the directory when it is time to; other roles change the session.
    private static async Task<bool> IsStillAcceptedAsync(
        CookieValidatePrincipalContext context,
        BffSessionSettings settings,
        BffOptions bff,
        string permissionClaimType)
    {
        var session = context.Principal!;
        var result = await context.HttpContext.RequestServices.GetRequiredService<SignInRecheck>()
            .RunAsync(session, context.Properties, settings);
        if (result.IsEnded)
            return false;

        if (result == RecheckResult.NotNow)
            return true;

        if (result.SignIn is { } signIn)
        {
            if (!await SessionTenants.IsStillInAsync(context.HttpContext, session, signIn, context.Properties, bff))
                return false;

            context.HttpContext.Features.Set(new RecheckedSignIn(signIn));
            context.ReplacePrincipal(BffClaims.WithPermissionsOf(signIn, session, bff, permissionClaimType));
        }

        SignInRecheck.MarkChecked(context.Properties, result.CheckedAt);
        context.ShouldRenew = true;
        return true;
    }

    private static void ConfigureOpenIdConnect(
        OpenIdConnectOptions oidc,
        BffOptions bff,
        string tenantClaimType,
        string permissionClaimType)
    {
        if (!bff.HasOpenIdConnect)
            return;   // OpenID Connect is off: not a sign-in scheme (BffOptions.Authority)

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

        oidc.Events.OnTokenValidated = async context =>
        {
            var idTokenTenants = SessionTenants.NamedByProvider(context.Principal!, context.Properties!, bff);
            var requested = SessionTenants.RequestedIn(context.Properties);
            if (!SessionTenants.TryChoose(idTokenTenants, requested, out var tenant)
                && idTokenTenants.Count == 0   // a provider that names tenants decides alone
                && await SessionTenants.IsMemberAsync(
                    context.HttpContext,
                    context.Principal!,
                    context.Scheme.Name,
                    requested))
                tenant = requested.ToString();
            if (requested is not null && tenant is null)
            {
                // Without who: the subject of an ID token is not the ID of an app user.
                await BffSecurityEvents.TenantRefusedAsync(
                    context.HttpContext,
                    context.Scheme.Name,
                    BffSecurityEvents.OtherTenant,
                    requested,
                    userId: null);
                context.Response.Redirect(
                    await SessionTenants.UrlInTenantAsync(
                        context.HttpContext,
                        requested,
                        BffDefaults.TenantNoAccessPath));
                context.HandleResponse();
                return;
            }

            SignInProof.OfProvider(context.Properties!, context.Principal!, bff);
            context.Properties!.Items[BffTicketStore.SignInItem] = SignInOf(context.Principal!, context.Scheme.Name);
            var principal = BffClaims.ToSessionPrincipal(
                context.Principal!,
                context.Scheme.Name,
                bff,
                tenant,
                tenantClaimType,
                permissionClaimType);
            if (principal is null)
            {
                context.Fail("The ID token has no 'sub' claim.");
                return;
            }

            var signIn = context.Principal!;
            context.Principal = principal;
            // In the ticket only the ID token, for id_token_hint at logout. The refresh token has an entry of its own;
            // no access token: same-host API calls need none.
            var idToken = context.TokenEndpointResponse?.IdToken ?? context.ProtocolMessage.IdToken;
            if (!string.IsNullOrEmpty(idToken))
                context.Properties!.StoreTokens([new AuthenticationToken { Name = "id_token", Value = idToken }]);
            var refreshToken = context.TokenEndpointResponse?.RefreshToken;
            ProviderSessions.Remember(context.Properties!, signIn, refreshToken);
            if (string.IsNullOrEmpty(refreshToken))
                BffLog.NoRefreshToken(LoggerOf(context.HttpContext));
        };
        oidc.Events.OnTicketReceived = async context =>
        {
            var tenant = SessionTenants.TenantOf(context.HttpContext, context.Principal);
            if (!await TenantPages.IsSuspendedAsync(context.HttpContext, context.Principal))
            {
                context.ReturnUri = await SessionTenants.UrlInTenantAsync(
                    context.HttpContext,
                    tenant,
                    context.ReturnUri ?? "/");
                return;
            }

            await BffSecurityEvents.TenantRefusedAsync(
                context.HttpContext,
                context.Scheme.Name,
                BffSecurityEvents.TenantSuspended,
                tenant,
                context.Principal?.FindFirst(BffClaims.Subject)?.Value);
            context.Response.Redirect(
                await SessionTenants.UrlInTenantAsync(context.HttpContext, tenant, BffDefaults.TenantSuspendedPath));
            context.HandleResponse();
        };
        // The provider refused the user, or the user cancelled there.
        oidc.Events.OnAccessDenied = async context =>
        {
            context.Response.Redirect(
                await SessionTenants.UrlInTenantAsync(
                    context.HttpContext,
                    SessionTenants.RequestedIn(context.Properties),
                    BffDefaults.SignInRefusedPath));
            context.HandleResponse();
        };
        // An old or repeated answer, a cookie that is gone, a provider that does not give the tokens.
        oidc.Events.OnRemoteFailure = async context =>
        {
            BffLog.SignInCallbackFailed(LoggerOf(context.HttpContext), context.Failure);
            context.Response.Redirect(
                await SessionTenants.UrlInTenantAsync(
                    context.HttpContext,
                    SessionTenants.RequestedIn(context.Properties),
                    BffDefaults.SignInFailedPath));
            context.HandleResponse();
        };
        // offline_access = a refresh token. A provider that lists its scopes without it would refuse the sign-in.
        oidc.Events.OnRedirectToIdentityProvider = async context =>
        {
            var configuration = await context.Options.ConfigurationManager!.GetConfigurationAsync(
                context.HttpContext.RequestAborted);
            var scopes = context.ProtocolMessage.Scope.Split(' ');
            if (!scopes.Contains(OpenIdConnectScope.OfflineAccess)
                && (configuration.ScopesSupported.Count == 0
                || configuration.ScopesSupported.Contains(OpenIdConnectScope.OfflineAccess)))
                context.ProtocolMessage.Scope += $" {OpenIdConnectScope.OfflineAccess}";
            if (bff.SecondStepAcrValues.Count > 0
                && StepUp.Of(context.Properties.RedirectUri) is { HasSecondStep: true })
                context.ProtocolMessage.AcrValues = string.Join(' ', bff.SecondStepAcrValues);
        };
        oidc.Events.OnRedirectToIdentityProviderForSignOut = context =>
        {
            // Keycloak needs it with post_logout_redirect_uri when there is no id_token_hint
            context.ProtocolMessage.ClientId = bff.ClientId;
            return Task.CompletedTask;
        };
    }

    private static ILogger LoggerOf(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(
            typeof(BffHostApplicationBuilderExtensions));

    private static string SignInOf(ClaimsPrincipal idToken, string scheme) =>
        $"{scheme}|{idToken.FindFirst("iss")?.Value}|{idToken.FindFirst(BffClaims.Subject)?.Value}";

    private static Task Status(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }
}
