using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// The <c>windows</c> sign-in scheme (ADR-0036): Negotiate is challenged once at <c>/bff/login?scheme=windows</c>, its user ends
/// in the BFF cookie (sub = SID). A stub handler stands in for Kerberos/NTLM under the Negotiate scheme.
/// </summary>
public sealed class SigningInWithWindows
{
    private const string AliceSid = "S-1-5-21-1004336348-1177238915-682003330-1001";
    private const string TellersGroupSid = "S-1-5-21-1004336348-1177238915-682003330-2001";

    [Fact]
    public async Task Login_with_the_windows_scheme_challenges_Negotiate()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync("/bff/login?scheme=windows");

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal("Negotiate", Assert.Single(login.Headers.WwwAuthenticate).Scheme);
    }

    [Fact]
    public async Task The_Negotiate_answer_to_the_login_signs_into_the_session_cookie_and_returns_to_the_local_path()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows&returnUrl=%2Faccounts");

        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal("/accounts", login.Headers.Location!.OriginalString);
        Assert.Contains(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Fact]
    public async Task The_session_has_the_SID_as_subject_and_the_Windows_account_name_without_Negotiate_on_later_requests()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");

        using var user = await browser.FetchAsync(BffDefaults.UserPath);

        Assert.Equal(HttpStatusCode.OK, user.StatusCode);
        using var json = JsonDocument.Parse(await user.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(AliceSid, json.RootElement.GetProperty("sub").GetString());
        Assert.Equal(@"CONTOSO\alice", json.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Windows_groups_grant_the_permissions_of_the_role_mapping()
    {
        await using var app = await StartAsync(new Dictionary<string, string?> { [$"Moderato:Bff:RolePermissions:{TellersGroupSid}:0"] = BffApp.ReadAccounts });
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");

        using var user = await browser.FetchAsync(BffDefaults.UserPath);

        using var json = JsonDocument.Parse(await user.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal([BffApp.ReadAccounts], json.RootElement.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    [Fact]
    public async Task The_schemes_list_windows_next_to_OpenID_Connect()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.FetchAsync(BffDefaults.SchemesPath);

        Assert.Equal([BffDefaults.OpenIdConnectScheme, BffDefaults.WindowsScheme], await SchemeNamesAsync(response));
    }

    [Fact]
    public async Task Without_an_authority_OpenID_Connect_is_off_and_windows_is_the_only_and_default_sign_in_scheme()
    {
        await using var app = await StartAsync(new Dictionary<string, string?> { ["Moderato:Bff:Authority"] = "", ["Moderato:Bff:ClientId"] = "" }, "Production");
        using var browser = app.CreateBrowser();

        using var schemes = await browser.FetchAsync(BffDefaults.SchemesPath);
        using var login = await browser.NavigateAsync("/bff/login");
        using var oidc = await browser.NavigateAsync($"/bff/login?scheme={Uri.EscapeDataString(BffDefaults.OpenIdConnectScheme)}");

        Assert.Equal([BffDefaults.WindowsScheme], await SchemeNamesAsync(schemes));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        await oidc.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.UnknownSignInScheme);
    }

    [Fact]
    public async Task Logout_of_a_windows_session_signs_out_only_the_session_cookie()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");
        using var user = await browser.FetchAsync(BffDefaults.UserPath);
        var logoutUrl = JsonElement.Parse(await user.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).GetProperty("logoutUrl").GetString()!;

        using var logout = await browser.NavigateAsync(logoutUrl + "&returnUrl=%2Fbye");

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal("/bye", logout.Headers.Location!.OriginalString);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    private static Task<BffApp> StartAsync(IReadOnlyDictionary<string, string?>? settings = null, string environmentName = "Testing") =>
        BffApp.StartAsync(settings, environmentName: environmentName, arrange: builder =>
        {
            builder.AddModeratoBffWindowsSignIn();
            builder.Services.Configure<AuthenticationOptions>(options =>
                options.Schemes.Single(scheme => scheme.Name == BffDefaults.WindowsScheme).HandlerType = typeof(StubNegotiateHandler));
        });

    /// <summary>The browser's answer to the Negotiate challenge: the same request with the stub's token.</summary>
    private static Task<HttpResponseMessage> NegotiateAsync(Browser browser, string path) =>
        browser.NavigateAsync(path, new AuthenticationHeaderValue("Negotiate", "alice"));

    private static async Task<string?[]> SchemeNamesAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return [.. json.RootElement.GetProperty("schemes").EnumerateArray().Select(scheme => scheme.GetProperty("name").GetString())];
    }

    /// <summary>
    /// Negotiate without Kerberos: <c>Authorization: Negotiate alice</c> authenticates CONTOSO\alice (SID, one group) and raises
    /// <see cref="NegotiateEvents.OnAuthenticated"/> as the real handler does; no header: the challenge.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "Created by the authentication system.")]
    private sealed class StubNegotiateHandler(IOptionsMonitor<NegotiateOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<NegotiateOptions>(options, logger, encoder)
    {
        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header) || header is not { Scheme: "Negotiate", Parameter: "alice" })
                return AuthenticateResult.NoResult();

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, @"CONTOSO\alice"), new Claim(ClaimTypes.PrimarySid, AliceSid), new Claim(ClaimTypes.GroupSid, TellersGroupSid)],
                "Kerberos", ClaimTypes.Name, ClaimTypes.GroupSid);
            var authenticated = new AuthenticatedContext(Context, Scheme, Options) { Principal = new ClaimsPrincipal(identity) };
            await Options.Events!.Authenticated(authenticated);
            if (authenticated.Result is not null)
                return authenticated.Result;

            authenticated.Success();
            return authenticated.Result!;
        }

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            Response.Headers.WWWAuthenticate = "Negotiate";
            return Task.CompletedTask;
        }
    }
}
