using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Units.AspNetCore;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>
/// The app as the template wires it with identity: the BFF (OpenID Connect against <see cref="FakeOidcProvider"/>,
/// claim <c>roles</c>), <c>AddModeratoIdentity</c> with the in-memory app user store (or the test's <c>store</c>), role
/// permissions in configuration (<c>teller</c>, <c>auditor</c>), tenants <c>acme</c> and <c>globex</c>, and <c>/me</c>
/// returning <see cref="ICurrentUser.UserId"/>.
/// </summary>
internal sealed class IdentityApp : IAsyncDisposable
{
    public const string ReadAccounts = "banking.accounts.read";
    public const string OpenAccounts = "banking.accounts.open";
    public const string ClientId = "bff-client";

    /// <summary>
    /// The OpenID Connect scheme's sign-in policy: <c>Open</c>, every unknown login creates an app user.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string?> OpenSignIn =
        new Dictionary<string, string?>
        {
            [$"Moderato:Identity:Schemes:{BffDefaults.OpenIdConnectScheme}:SignIn"] = "Open"
        };

    private readonly WebApplication _app;
    private readonly HttpMessageHandler _backchannel;

    private IdentityApp(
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

    public IAppUserStore Users => _app.Services.GetRequiredService<IAppUserStore>();

    public static async Task<IdentityApp> StartAsync(
        Action<ModeratoIdentityBuilder>? identity = null,
        IReadOnlyDictionary<string, string?>? settings = null,
        string environment = "Testing",
        Action<WebApplicationBuilder>? arrange = null,
        Action<WebApplication>? map = null,
        Action<WebApplicationBuilder>? store = null,
        bool isMultiTenant = true,
        Action<TenantResolutionBuilder>? tenants = null,
        bool hasTenantInPath = false)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var identityProvider = new FakeOidcProvider(IdentityProviderOptions(), time);
        var backchannel = identityProvider.CreateBackchannelHandler();
        var builder = WebApplication.CreateSlimBuilder(
            new WebApplicationOptions { EnvironmentName = environment, ContentRootPath = AppContext.BaseDirectory });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Bff:Authority"] = identityProvider.Issuer,
            ["Moderato:Bff:ClientId"] = ClientId,
            ["Moderato:Identity:Passwords:Peppers:v1"] = Guid.NewGuid().ToString(),
            [$"Moderato:Identity:KnownEmail:{BffDefaults.OpenIdConnectScheme}"] = "Refuse",
            ["Moderato:Identity:RolePermissions:teller:0"] = ReadAccounts,
            ["Moderato:Identity:RolePermissions:teller:1"] = OpenAccounts,
            ["Moderato:Identity:RolePermissions:auditor:0"] = ReadAccounts,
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
        if (isMultiTenant)
            builder.Services.AddModeratoMultiTenancy(builder.Configuration);
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddPermissions(ReadAccounts, OpenAccounts);
        // production-like environments need a keyed session store
        builder.Services.AddKeyedSingleton<Microsoft.Extensions.Caching.Distributed.IDistributedCache>(
            BffDefaults.SessionStoreKey,
            new Microsoft.Extensions.Caching.Distributed.MemoryDistributedCache(
                Microsoft.Extensions.Options.Options.Create(
                    new Microsoft.Extensions.Caching.Memory.MemoryDistributedCacheOptions())));
        builder.AddModeratoBff();
        store?.Invoke(builder);
        builder.AddModeratoIdentity(i =>
        {
            if (store is null)
                i.UseInMemoryAppUserStore();
            identity?.Invoke(i);
        });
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
        arrange?.Invoke(builder);

        var app = builder.Build();
        app.UseModeratoProblemDetails();
        var hasUnits = app.Services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(UnitLinks));
        if (hasTenantInPath)
            app.UseModeratoTenantAddress();
        if (hasUnits)
            app.UseModeratoUnitAddress();
        app.UseAuthentication();
        app.UseModeratoBff();
        app.UseModeratoCurrentUser();
        if (isMultiTenant)
            app.UseModeratoTenantResolution();
        if (hasUnits)
            app.UseModeratoUnitResolution();
        app.UseAuthorization();
        app.Services.GetRequiredService<ISignInPipeline>().UseAfterAuthorization(app);

        app.MapModeratoBff();
        var modules = app.MapGroup("").RequireBffCsrfHeader();
        modules.MapGet(
            "/me",
            (ICurrentUser user) => TypedResults.Ok(new MeResponse(user.UserId))).RequireAuthorization();
        modules.MapPost("/accounts", () => TypedResults.NoContent()).RequireAuthorization(OpenAccounts);
        map?.Invoke(app);

        await app.StartAsync(TestContext.Current.CancellationToken);
        return new IdentityApp(app, identityProvider, backchannel, time);
    }

    /// <summary>The login provider of an OpenID Connect login: <c>&lt;scheme&gt;|&lt;issuer&gt;</c>.</summary>
    public static string OidcLoginProvider(IdentityApp app) =>
        $"{BffDefaults.OpenIdConnectScheme}|{app.IdentityProvider.Issuer}";

    public Browser CreateBrowser() => new(_app.GetTestServer(), Time);

    /// <summary>
    /// The whole OpenID Connect sign-in: <c>/bff/login</c>, the identity provider, the callback. Returns the callback's
    /// response.
    /// </summary>
    public async Task<HttpResponseMessage> SignInAsync(Browser browser, FakeOidcUser user, string? tenant = null)
    {
        using var login = await browser.NavigateAsync("/bff/login" + (tenant is null ? "" : $"?tenant={tenant}"));
        var authorization = IdentityProvider.Authorize(login.Headers.Location!, user);
        return await browser.PostFormAsync(authorization.RedirectUri, authorization.Fields, isCrossSite: true);
    }

    /// <summary>A browser signed in through OpenID Connect.</summary>
    public async Task<Browser> SignedInBrowserAsync(FakeOidcUser user)
    {
        var browser = CreateBrowser();
        using var callback = await SignInAsync(browser, user);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        return browser;
    }

    /// <summary>A browser signed in as a persona of <c>personas.json</c>.</summary>
    public async Task<Browser> PersonaBrowserAsync(string persona)
    {
        var browser = CreateBrowser();
        using var login = await browser.NavigateAsync($"/bff/login?scheme=persona&persona={persona}");
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return browser;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _backchannel.Dispose();
        IdentityProvider.Dispose();
    }

    private static FakeOidcProviderOptions IdentityProviderOptions()
    {
        var options = new FakeOidcProviderOptions { Issuer = new Uri("https://idp.test/"), ClientId = ClientId };
        options.RedirectUris.Add("https://app.test/bff/signin-oidc");
        options.PostLogoutRedirectUris.Add("https://app.test/bff/signout-callback-oidc");
        return options;
    }

    internal sealed record MeResponse(string? UserId);
}
