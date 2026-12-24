using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// Several sign-in schemes end in the one BFF cookie (ADR-0036): <c>/bff/login?scheme=</c>, <c>/bff/schemes</c>, logout
/// of that scheme only.
/// </summary>
public sealed class ChoosingASignInScheme
{
    private const string Quick = "quick";

    [Fact]
    public async Task The_schemes_list_OpenID_Connect_and_the_additional_sign_in_schemes_with_their_display_names()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.FetchAsync(BffDefaults.SchemesPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            [(BffDefaults.OpenIdConnectScheme, "OpenIdConnect"), (Quick, "Quick sign-in")],
            json.RootElement.GetProperty("schemes").EnumerateArray().Select(
                scheme => (scheme.GetProperty("name").GetString(), scheme.GetProperty("displayName").GetString())));
    }

    [Fact]
    public async Task Login_with_a_scheme_challenges_that_scheme_and_its_sign_in_ends_in_the_session_cookie()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync("/bff/login?scheme=quick&returnUrl=%2Faccounts");
        using var user = await browser.FetchAsync("/bff/user");

        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal("/accounts", login.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, user.StatusCode);
    }

    [Fact]
    public async Task Login_with_a_scheme_that_is_not_a_sign_in_scheme_is_rejected()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.NavigateAsync(
            $"/bff/login?scheme={Uri.EscapeDataString(BffDefaults.CookieScheme)}");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.UnknownSignInScheme);
    }

    [Fact]
    public async Task Logout_of_a_scheme_without_a_sign_out_signs_out_only_the_session_cookie()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var login = await browser.NavigateAsync("/bff/login?scheme=quick");

        using var logout = await browser.NavigateAsync("/bff/logout?sid=quick-session&returnUrl=%2Fbye");

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal("/bye", logout.Headers.Location!.OriginalString);
        using var gone = await browser.FetchAsync(BffDefaults.UserPath);
        Assert.Equal(HttpStatusCode.Unauthorized, gone.StatusCode);
    }

    [Fact]
    public async Task With_a_choice_login_goes_to_the_sign_in_page_which_offers_every_scheme()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync("/bff/login?returnUrl=%2Faccounts");
        var state = await browser.SignInStateAsync("?returnUrl=%2Faccounts");

        Assert.Equal("/account?returnUrl=%2Faccounts", login.Headers.Location!.OriginalString);
        Assert.False(state.GetProperty("hasLocalAccounts").GetBoolean());
        Assert.Equal(
            [
                (null, $"/bff/login?scheme={BffDefaults.OpenIdConnectScheme}&returnUrl=%2Faccounts"),
                ("Quick sign-in", "/bff/login?scheme=quick&returnUrl=%2Faccounts")
            ],
            state.GetProperty("methods").EnumerateArray().Select(
                method => (method.GetProperty("displayName").GetString(), method.GetProperty("url").GetString())));
    }

    [Fact]
    public async Task The_provider_has_the_name_the_app_gave_it()
    {
        await using var app = await StartAsync(authorityDisplayName: "Contoso");
        using var browser = app.CreateBrowser();

        var state = await browser.SignInStateAsync();

        Assert.Equal("Contoso", state.GetProperty("methods")[0].GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task With_one_scheme_login_goes_straight_to_it()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync("/bff/login");

        Assert.StartsWith(
            app.IdentityProvider.Issuer,
            login.Headers.Location!.OriginalString,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_signed_in_user_can_continue()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var signedIn = await browser.NavigateAsync("/bff/login?scheme=quick");

        var next = (await browser.SignInStateAsync("?returnUrl=%2Faccounts")).GetProperty("continueAs");
        using var login = await browser.NavigateAsync(next.GetProperty("url").GetString()!);

        Assert.Equal("Quinn", next.GetProperty("name").GetString());
        Assert.Equal("/accounts", login.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task When_the_session_is_over_the_user_can_continue_with_the_provider_that_may_still_know_them()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var signedIn = await browser.NavigateAsync("/bff/login?scheme=quick");
        browser.SetCookie(browser.Cookies.Single(cookie => cookie.Name == "__Host-bff") with { Value = "gone" });

        var next = (await browser.SignInStateAsync()).GetProperty("continueAs");

        Assert.Equal("Quinn", next.GetProperty("name").GetString());
        Assert.Equal("/bff/login?scheme=quick&returnUrl=%2F", next.GetProperty("url").GetString());
        Assert.DoesNotContain(
            browser.Cookies,
            cookie => cookie.Value.Contains("Quinn", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task After_a_sign_out_the_page_names_nobody()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var signedIn = await browser.NavigateAsync("/bff/login?scheme=quick");
        using var logout = await browser.NavigateAsync("/bff/logout?sid=quick-session");

        var state = await browser.SignInStateAsync();

        Assert.False(state.TryGetProperty("continueAs", out _));
    }

    private static Task<BffApp> StartAsync(string? authorityDisplayName = null) =>
        BffApp.StartAsync(configure: bff =>
        {
            bff.AuthorityDisplayName = authorityDisplayName;
            bff.AdditionalSignInSchemes.Add(Quick);
        }, arrange: builder =>
            builder.Services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, QuickSignInHandler>(
                Quick,
                "Quick sign-in",
                _ => { }));

    /// <summary>
    /// A sign-in scheme that is not remote: its challenge signs straight into the BFF cookie (as the persona scheme
    /// does).
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by the authentication system.")]
    private sealed class QuickSignInHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(AuthenticateResult.NoResult());

        protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            var identity = new ClaimsIdentity(
                [
                    new Claim("sub", "q-1"),
                    new Claim("name", "Quinn"),
                    new Claim(BffDefaults.SessionIdClaimType, "quick-session"),
                    new Claim(BffDefaults.SignInSchemeClaimType, Quick)
                ],
                Quick,
                "sub",
                ClaimTypes.Role);
            await Context.SignInAsync(BffDefaults.CookieScheme, new ClaimsPrincipal(identity), properties);
            Context.Response.Redirect(properties.RedirectUri ?? "/");
        }
    }
}
