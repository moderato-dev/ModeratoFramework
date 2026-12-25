using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.AccountMail;
using Moderato.Testing.Integration;

namespace Ticketing.FlowTests.Fixtures;

public sealed class SignInTicketingApi(
    TestSqlServer sqlServer
) : TicketingApi(sqlServer)
{
    private const string SessionOrTestUser = "session-or-test-user";
    private const string ClientId = "ticketing-flow-tests";
    private static readonly Uri Origin = new("https://localhost/");

    private FakeOidcProvider? _identityProvider;
    private HttpMessageHandler? _backchannel;

    private FakeOidcProvider IdentityProvider =>
        _identityProvider ?? throw new InvalidOperationException("The fixture has not started.");

    protected override void ConfigureTransport(ModeratoWebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
#pragma warning disable MOD0302 // Cookies, ID tokens and the in-memory session expire on the real clock: start there.
        factory.Time.SetUtcNow(TimeProvider.System.GetUtcNow());
#pragma warning restore MOD0302
        var options = new FakeOidcProviderOptions { Issuer = new Uri("https://idp.test/"), ClientId = ClientId };
        options.RedirectUris.Add($"{Origin}bff/signin-oidc");
        _identityProvider = new FakeOidcProvider(options, factory.Time);
        _backchannel = _identityProvider.CreateBackchannelHandler();
        factory
            .WithSetting(
                ConfigurationPath.Combine(BffDefaults.SectionName, nameof(BffOptions.Authority)),
                _identityProvider.Issuer)
            .WithSetting(ConfigurationPath.Combine(BffDefaults.SectionName, nameof(BffOptions.ClientId)), ClientId)
            .ConfigureServices(services =>
            {
                services.Configure<OpenIdConnectOptions>(
                    BffDefaults.OpenIdConnectScheme,
                    oidc => oidc.BackchannelHttpHandler = _backchannel);
                // The test scheme is the factory's default: a browser's request needs the session cookie read.
                services.AddAuthentication().AddPolicyScheme(SessionOrTestUser, null, policy =>
                    policy.ForwardDefaultSelector = context => context.Request.Headers.ContainsKey(HeaderNames.Cookie)
                        ? BffDefaults.CookieScheme
                        : TestAuthentication.SchemeName);
                services.PostConfigure<AuthenticationOptions>(
                    options => options.DefaultAuthenticateScheme = SessionOrTestUser);
            });
    }

    public WebApplicationFactory<Program> RestartedHost() => Factory.WithWebHostBuilder(_ => { });

    public async Task<string> SignInAsync(FakeOidcUser user, WebApplicationFactory<Program>? host = null)
    {
        var session = await SessionAsync(user, "/bff/login", host);
        Assert.NotNull(session);
        return session.Value.GetProperty("sub").GetString()!;
    }

    // /bff/user after the sign-in; null when it was refused.
    public async Task<JsonElement?> SessionAsync(
        FakeOidcUser user,
        string signInPath,
        WebApplicationFactory<Program>? host = null)
    {
        using var browser = Browser(host);
        return await SessionAsync(browser, user, signInPath);
    }

    // The link of the mail, opened in a new browser: /bff/user after the sign-in, null when it was refused.
    public async Task<JsonElement?> AcceptInvitationAsync(FakeOidcUser user, Uri link)
    {
        ArgumentNullException.ThrowIfNull(link);
        using var browser = Browser();
        browser.DefaultRequestHeaders.Add("X-CSRF", "1");
        using var opened = await browser.PostAsJsonAsync(
            new Uri("/api/moderato/identity/account/invitation", UriKind.Relative),
            new OpenInvitationRequest { Token = link.Fragment[1..] },
            TestContext.Current.CancellationToken);
        await opened.AssertStatusAsync(HttpStatusCode.OK);
        var page = await opened.ReadAsync<OpenInvitationResponse>();
        browser.DefaultRequestHeaders.Remove("X-CSRF");
        return await SessionAsync(browser, user, page.SignInPath!);
    }

    private HttpClient Browser(WebApplicationFactory<Program>? host = null) =>
        (host ?? Factory).CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = Origin, AllowAutoRedirect = false });

    private async Task<JsonElement?> SessionAsync(HttpClient browser, FakeOidcUser user, string signInPath)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var login = await browser.GetAsync(new Uri(signInPath, UriKind.Relative), cancellation);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        var authorization = IdentityProvider.Authorize(login.Headers.Location!, user);
        using var form = new FormUrlEncodedContent(authorization.Fields);
        using var callback = await browser.PostAsync(authorization.RedirectUri, form, cancellation);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);

        browser.DefaultRequestHeaders.Add("X-CSRF", "1");
        using var session = await browser.GetAsync(new Uri("/bff/user", UriKind.Relative), cancellation);
        return session.StatusCode == HttpStatusCode.Unauthorized
            ? null
            : await session.Content.ReadFromJsonAsync<JsonElement>(cancellation);
    }

    protected override async ValueTask DisposeAsyncCore()
    {
        await base.DisposeAsyncCore();
        _backchannel?.Dispose();
        _identityProvider?.Dispose();
    }
}
