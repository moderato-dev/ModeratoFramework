using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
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
/// The app as the template wires it: one host for API and BFF, the pipeline order of the package doc, tenants <c>acme</c> and
/// <c>globex</c>, Keycloak-style role mapping (<c>teller</c>, <c>auditor</c>), module endpoints under a group with
/// <see cref="BffEndpointConventionBuilderExtensions.RequireBffCsrfHeader{TBuilder}"/>, and the fake identity provider as the
/// OIDC back channel. Time is fake, started at the real clock: ID token lifetimes are checked against the real clock.
/// </summary>
internal sealed class BffApp : IAsyncDisposable
{
    public const string ReadAccounts = "accounts.read";
    public const string OpenAccounts = "accounts.open";

    private readonly WebApplication _app;

    private BffApp(WebApplication app, FakeIdentityProvider identityProvider, FakeTimeProvider time)
    {
        _app = app;
        IdentityProvider = identityProvider;
        Time = time;
    }

    public FakeIdentityProvider IdentityProvider { get; }

    public FakeTimeProvider Time { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<BffApp> StartAsync(IReadOnlyDictionary<string, string?>? settings = null, Action<BffOptions>? configure = null)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var identityProvider = new FakeIdentityProvider(time);
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Bff:Authority"] = FakeIdentityProvider.Authority.ToString(),
            ["Moderato:Bff:ClientId"] = FakeIdentityProvider.ClientId,
            ["Moderato:Bff:ClientSecret"] = FakeIdentityProvider.ClientSecret,
            ["Moderato:Bff:RoleClaimType"] = "realm_access.roles",
            ["Moderato:Bff:RolePermissions:teller:0"] = ReadAccounts,
            ["Moderato:Bff:RolePermissions:teller:1"] = OpenAccounts,
            ["Moderato:Bff:RolePermissions:auditor:0"] = ReadAccounts,
            ["Moderato:MultiTenancy:Tenants:0:Id"] = "acme",
            ["Moderato:MultiTenancy:Tenants:0:Name"] = "Acme",
            ["Moderato:MultiTenancy:Tenants:1:Id"] = "globex",
            ["Moderato:MultiTenancy:Tenants:1:Name"] = "Globex",
        });
        if (settings is not null) builder.Configuration.AddInMemoryCollection(settings);

        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddModeratoMultiTenancy(builder.Configuration);
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddPermissions(ReadAccounts, OpenAccounts);
        builder.AddModeratoBff(configure);
        builder.Services.Configure<OpenIdConnectOptions>(BffDefaults.OpenIdConnectScheme, options =>
        {
            options.BackchannelHttpHandler = identityProvider;
            // IdentityModel checks token lifetimes against the real clock; this isolated test runs on the fixture's clock.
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
        builder.Services.AddModeratoTenantResolution();

        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseAuthentication();
        app.UseModeratoBff();
        app.UseModeratoCurrentUser();
        app.UseModeratoTenantResolution();
        app.UseAuthorization();

        app.MapModeratoBff();
        var modules = app.MapGroup("").RequireBffCsrfHeader();
        modules.MapGet("/accounts", (ITenantContext tenant, ICurrentUser user) => TypedResults.Ok(new AccountsResponse(tenant.TenantId?.ToString(), user.UserId)))
            .RequireAuthorization(ReadAccounts);
        modules.MapPost("/accounts", () => TypedResults.NoContent()).RequireAuthorization(OpenAccounts);
        modules.MapQuery("/accounts", () => TypedResults.Ok()).RequireAuthorization(ReadAccounts);
        modules.MapGet("/status", () => TypedResults.Ok("up")).AllowAnonymous().SkipTenantResolution();
        app.MapGet("/not-an-api", () => TypedResults.Ok("page")).AllowAnonymous();

        await app.StartAsync(TestContext.Current.CancellationToken);
        return new BffApp(app, identityProvider, time);
    }

    public Browser CreateBrowser() => new(_app.GetTestServer(), Time);

    /// <summary>The whole sign-in: <c>/bff/login</c>, the identity provider, the callback. Returns the callback's response.</summary>
    public async Task<HttpResponseMessage> SignInAsync(Browser browser, FakeUser user, string returnUrl = "/")
    {
        using var login = await browser.NavigateAsync("/bff/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
        var authorization = IdentityProvider.Authorize(login.Headers.Location!, user);
        return await browser.PostFormAsync(authorization.RedirectUri, authorization.Fields);
    }

    /// <summary>A signed-in browser.</summary>
    public async Task<Browser> SignedInBrowserAsync(FakeUser user)
    {
        var browser = CreateBrowser();
        using var callback = await SignInAsync(browser, user);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, callback.StatusCode);
        return browser;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        IdentityProvider.Dispose();
    }

    internal sealed record AccountsResponse(string? TenantId, string? UserId);
}
