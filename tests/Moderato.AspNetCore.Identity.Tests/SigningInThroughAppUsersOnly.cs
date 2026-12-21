using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>
/// With identity, every session is an app user's (ADR-0036): a sign-in scheme that does not go through the app users
/// (sign-in policy, <c>sub</c> = app user id) stops the host at start, and a cookie sign-in past them fails.
/// </summary>
public sealed class SigningInThroughAppUsersOnly
{
    private const string Quick = "quick";

    [Fact]
    public async Task The_host_refuses_to_start_with_an_extra_sign_in_scheme_that_bypasses_the_app_users()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => IdentityApp.StartAsync(arrange: builder =>
            {
                builder.Services.Configure<BffOptions>(bff => bff.AdditionalSignInSchemes.Add(Quick));
                builder.Services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, QuickSignInHandler>(
                    Quick,
                    "Quick sign-in",
                    _ => { });
            }));

        Assert.Contains(Quick, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_cookie_sign_in_that_skipped_the_app_users_fails()
    {
        await using var app = await IdentityApp.StartAsync(map: web => web.MapGet("/sneak-in", async (
            HttpContext context) =>
        {
            await context.SignInAsync(BffDefaults.CookieScheme, QuickSignInHandler.Principal());
            return TypedResults.NoContent();
        }));
        using var browser = app.CreateBrowser();

        using var response = await browser.NavigateAsync("/sneak-in");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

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
        public static ClaimsPrincipal Principal() =>
            new(
                new ClaimsIdentity(
                    [new Claim("sub", "q-1"), new Claim(BffDefaults.SessionIdClaimType, "quick-session")],
                    Quick,
                    "sub",
                    ClaimTypes.Role));

        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(AuthenticateResult.NoResult());

        protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            await Context.SignInAsync(BffDefaults.CookieScheme, Principal(), properties);
            Context.Response.Redirect(properties.RedirectUri ?? "/");
        }
    }
}
