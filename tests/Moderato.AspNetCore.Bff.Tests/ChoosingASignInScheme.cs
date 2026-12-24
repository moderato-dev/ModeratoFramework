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

    private static Task<BffApp> StartAsync() =>
        BffApp.StartAsync(configure: bff => bff.AdditionalSignInSchemes.Add(Quick), arrange: builder =>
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
