using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// The app as the template wires it: one host for API and BFF, the pipeline order of the package doc, tenants
/// <c>acme</c> and <c>globex</c>, Keycloak-style role mapping (<c>teller</c>, <c>auditor</c>), module endpoints under a
/// group with <see cref="BffEndpointConventionBuilderExtensions.RequireBffCsrfHeader{TBuilder}"/>, and the fake
/// identity provider (<see cref="FakeOidcProvider"/>) as the OIDC back channel. Time is fake, started at the real
/// clock: ID token lifetimes are checked against the real clock.
/// </summary>
internal sealed class BffApp : IAsyncDisposable
{
    public const string ReadAccounts = "accounts.read";
    public const string OpenAccounts = "accounts.open";
    public const string ClientId = "bff-client";
    public const string ClientSecret = "bff-secret";

    private readonly WebApplication _app;
    private readonly HttpMessageHandler _backchannel;

    private BffApp(
        WebApplication app,
        FakeOidcProvider identityProvider,
        HttpMessageHandler backchannel,
        FakeTimeProvider time)
    {
        _app = app;
        IdentityProvider = identityProvider;
        _backchannel = backchannel;
        Time = time;
    }

    public FakeOidcProvider IdentityProvider { get; }

    public FakeTimeProvider Time { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<BffApp> StartAsync(
        IReadOnlyDictionary<string, string?>? settings = null,
        Action<BffOptions>? configure = null,
        Action<WebApplicationBuilder>? arrange = null,
        string environmentName = "Testing",
        bool hasSessionStore = true,
        bool isPublicClient = false,
        bool isMultiTenant = true,
        Action<TenantResolutionBuilder>? tenants = null,
        Action<BffSessionSettings>? session = null,
        BffApp? otherInstanceOf = null)
    {
        // Another instance of the same app: the same provider and clock; the test gives both one session store.
        var time = otherInstanceOf?.Time
            ?? new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var identityProvider = otherInstanceOf?.IdentityProvider
            ?? new FakeOidcProvider(IdentityProviderOptions(isPublicClient), time);
        var backchannel = identityProvider.CreateBackchannelHandler();
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = environmentName });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Bff:Authority"] = identityProvider.Issuer,
            ["Moderato:Bff:ClientId"] = ClientId,
            ["Moderato:Bff:ClientSecret"] = isPublicClient ? null : ClientSecret,
            ["Moderato:Bff:RoleClaimType"] = "realm_access.roles",
            ["Moderato:Bff:RolePermissions:teller:0"] = ReadAccounts,
            ["Moderato:Bff:RolePermissions:teller:1"] = OpenAccounts,
            ["Moderato:Bff:RolePermissions:auditor:0"] = ReadAccounts,
            ["Moderato:MultiTenancy:Tenants:0:Id"] = TestTenants.Acme,
            ["Moderato:MultiTenancy:Tenants:0:Slug"] = "acme",
            ["Moderato:MultiTenancy:Tenants:0:Name"] = "Acme",
            ["Moderato:MultiTenancy:Tenants:1:Id"] = TestTenants.Globex,
            ["Moderato:MultiTenancy:Tenants:1:Slug"] = "globex",
            ["Moderato:MultiTenancy:Tenants:1:Name"] = "Globex",
        });
        if (settings is not null)
            builder.Configuration.AddInMemoryCollection(settings);

        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddModeratoMultiTenancy(builder.Configuration);
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddPermissions(ReadAccounts, OpenAccounts);
        builder.AddModeratoBff(configure, session);
        builder.Services.Configure<OpenIdConnectOptions>(BffDefaults.OpenIdConnectScheme, options =>
        {
            options.BackchannelHttpHandler = backchannel;
            // IdentityModel checks token lifetimes against the real clock; this isolated test runs on the fixture's
            // clock.
            options.TokenValidationParameters.LifetimeValidator = (notBefore, expires, _, parameters) =>
            {
                var now = time.GetUtcNow().UtcDateTime;
                return expires is { } until
                    && (notBefore is null || notBefore.Value - parameters.ClockSkew <= now)
                    && now < until + parameters.ClockSkew;
            };
        });
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoCurrentUser();
        if (isMultiTenant)
            builder.Services.AddModeratoTenantResolution(tenants ?? (chosen => chosen.UseClaim()));
        if (hasSessionStore)
            // the real stores run on the real clock
            builder.Services.AddKeyedSingleton<IDistributedCache>(BffDefaults.SessionStoreKey, new FakeTimeCache(time));
        arrange?.Invoke(builder);

        var app = builder.Build();
        // as UseModerato() (Moderato.Hosting) runs it
        var signIn = app.Services.GetRequiredService<ISignInPipeline>();
        app.UseModeratoProblemDetails();
        if (isMultiTenant)
            app.UseModeratoTenantAddress();
        app.UseAuthentication();
        signIn.UseAfterAuthentication(app);
        app.UseModeratoCurrentUser();
        if (isMultiTenant)
            app.UseModeratoTenantResolution();
        app.UseAuthorization();
        signIn.UseAfterAuthorization(app);

        var modules = signIn.MapEndpoints(app);
        modules.MapGet(
            "/accounts",
            (ITenantContext tenant, ICurrentUser user) => TypedResults.Ok(
                new AccountsResponse(tenant.TenantId?.ToString(), user.UserId)))
            .RequireAuthorization(ReadAccounts);
        modules.MapPost("/accounts", () => TypedResults.NoContent()).RequireAuthorization(OpenAccounts);
        modules.MapGet(
            "/session-claims",
            (
                System.Security.Claims.ClaimsPrincipal user) => TypedResults.Ok(
                    user.Claims.Select(claim => claim.Type))).RequireAuthorization().SkipTenantResolution();
        modules.MapGet(
            "/session-scheme",
            (System.Security.Claims.ClaimsPrincipal user) => TypedResults.Ok(
                user.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value)).RequireAuthorization();
        modules.MapQuery("/accounts", () => TypedResults.Ok()).RequireAuthorization(ReadAccounts);
        modules.MapGet("/slow", async (HttpContext context) =>
        {
            var gate = context.RequestServices.GetRequiredService<OpeningTwoTenants.Gate>();
            gate.Entered.SetResult();
            await gate.Release.Task;
            return TypedResults.Ok();
        }).RequireAuthorization();
        modules.MapGet(
            "/origin",
            (ICurrentOrigin origin) => TypedResults.Ok(origin.Origin.SessionId)).RequireAuthorization();
        modules.MapDelete("/accounts", () => TypedResults.NoContent())
            .RequireAuthorization(ReadAccounts)
            .RequireRecentSignIn(TimeSpan.FromMinutes(5));
        modules.MapGroup("/platform").RequireSignIn(SignInRequirement.With("staff"))
            .MapGet("/tenants", () => TypedResults.Ok());
        modules.MapGet("/accounts/export", () => TypedResults.Ok("file")).RequireAuthorization(ReadAccounts)
            .WithMetadata(OpenedByBrowserMetadata.Instance);
        modules.MapGet("/status", () => TypedResults.Ok("up")).AllowAnonymous().SkipTenantResolution();
        app.MapGet("/not-an-api", () => TypedResults.Ok("page")).AllowAnonymous();

        await app.StartAsync(TestContext.Current.CancellationToken);
        return new BffApp(app, identityProvider, backchannel, time);
    }

    /// <summary>
    /// The ticket the session store holds for the browser's cookie (the cookie itself carries only the session key).
    /// </summary>
    public async Task<Microsoft.AspNetCore.Authentication.AuthenticationTicket> StoredTicketAsync(Browser browser)
    {
        var options = Services
            .GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<
                Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>>()
            .Get(BffDefaults.CookieScheme);
        var stub = options.TicketDataFormat.Unprotect(
            Assert.Single(browser.Cookies, cookie => cookie.Name == "__Host-bff").Value)!;
        var key = stub.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")!.Value;
        await using var scope = Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        return (await options.SessionStore!.RetrieveAsync(key, context, TestContext.Current.CancellationToken))!;
    }

    public Browser CreateBrowser() => new(_app.GetTestServer(), Time);

    /// <summary>A call of the identity provider's server to the app: no cookies, no headers of the shell.</summary>
    public async Task<HttpResponseMessage> PostFromProviderAsync(
        string path,
        IReadOnlyDictionary<string, string> fields)
    {
        using var client = _app.GetTestServer().CreateClient();
        using var content = new FormUrlEncodedContent(fields);
        return await client.PostAsync(new Uri(Browser.Origin, path), content, TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// The whole sign-in: <c>/bff/login</c> (under <paramref name="at"/>, e.g. <c>/t/acme</c>), the identity provider,
    /// the callback. Returns the callback's response.
    /// </summary>
    public async Task<HttpResponseMessage> SignInAsync(
        Browser browser,
        FakeOidcUser user,
        string returnUrl = "/",
        string? tenant = null,
        string at = "")
    {
        using var login = await browser.NavigateAsync(
            $"{at}/bff/login?scheme={BffDefaults.OpenIdConnectScheme}&returnUrl={Uri.EscapeDataString(returnUrl)}"
            + (tenant is null ? "" : $"&tenant={tenant}"));
        var authorization = IdentityProvider.Authorize(login.Headers.Location!, user);
        return await browser.PostFormAsync(authorization.RedirectUri, authorization.Fields, isCrossSite: true);
    }

    /// <summary>A signed-in browser.</summary>
    public async Task<Browser> SignedInBrowserAsync(FakeOidcUser user)
    {
        var browser = CreateBrowser();
        using var callback = await SignInAsync(browser, user);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, callback.StatusCode);
        return browser;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _backchannel.Dispose();
        IdentityProvider.Dispose();
    }

    // Keycloak-style: roles in realm_access.roles, as the app reads them.
    private static FakeOidcProviderOptions IdentityProviderOptions(bool isPublicClient)
    {
        var options = new FakeOidcProviderOptions
        {
            Issuer = new Uri("https://idp.test/realms/test"),
            ClientId = ClientId,
            ClientSecret = isPublicClient ? null : ClientSecret,
            RoleClaimType = "realm_access.roles",
        };
        options.RedirectUris.Add("https://app.test/bff/signin-oidc");
        options.RedirectUris.Add("https://*.app.test/bff/signin-oidc");
        options.PostLogoutRedirectUris.Add("https://app.test/bff/signout-callback-oidc");
        options.PostLogoutRedirectUris.Add("https://*.app.test/bff/signout-callback-oidc");
        return options;
    }

    internal sealed record AccountsResponse(string? TenantId, string? UserId);
}
