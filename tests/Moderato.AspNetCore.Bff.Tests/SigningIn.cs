using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Bff.Tests;

public sealed class SigningIn
{
    private static readonly FakeOidcUser Jan = new("u-1", "Jan Janssens")
    {
        Email = "jan@example.test",
        Tenant = "acme",
        TenantId = Guid.Parse(TestTenants.Acme),
        Roles = ["teller"]
    };

    [Fact]
    public async Task Login_redirects_to_the_identity_provider_with_the_code_flow_PKCE_state_and_nonce()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.NavigateAsync("/bff/login?returnUrl=%2Faccounts");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal(
            app.IdentityProvider.AuthorizationEndpoint.GetLeftPart(UriPartial.Path),
            location.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.Equal("code", query["response_type"].ToString());
        Assert.Equal("S256", query["code_challenge_method"].ToString());
        Assert.NotEmpty(query["code_challenge"].ToString());
        Assert.NotEmpty(query["state"].ToString());
        Assert.NotEmpty(query["nonce"].ToString());
        Assert.Equal("https://app.test/bff/signin-oidc", query["redirect_uri"].ToString());
        Assert.Equal(["openid", "profile", "email", "offline_access"], query["scope"].ToString().Split(' '));
    }

    [Fact]
    public async Task An_answer_of_the_provider_that_cannot_be_used_ends_on_a_page_to_start_again()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.PostFormAsync(
            new Uri("https://app.test/bff/signin-oidc"),
            new Dictionary<string, string> { ["code"] = "old", ["state"] = "unknown" },
            isCrossSite: true);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/sign-in-refused?reason=failed", response.Headers.Location!.OriginalString);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Fact]
    public async Task The_code_is_redeemed_with_the_client_secret_and_the_PKCE_verifier()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, Jan);

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.NotEmpty(app.IdentityProvider.LastTokenRequest["code_verifier"]);
        Assert.Equal(BffApp.ClientSecret, app.IdentityProvider.LastTokenRequest["client_secret"]);
    }

    [Fact]
    public async Task A_public_client_signs_in_with_the_PKCE_verifier_and_no_secret()
    {
        await using var app = await BffApp.StartAsync(isPublicClient: true);
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, Jan);
        using var user = await browser.FetchAsync("/bff/user");

        Assert.Equal(HttpStatusCode.OK, user.StatusCode);
        Assert.NotEmpty(app.IdentityProvider.LastTokenRequest["code_verifier"]);
        Assert.DoesNotContain("client_secret", app.IdentityProvider.LastTokenRequest.Keys);
    }

    [Fact]
    public async Task The_callback_sets_an_HttpOnly_Secure_SameSite_Strict_host_only_cookie_and_returns_to_the_url()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, Jan, "/accounts?page=2#top");

        Assert.Equal("/accounts?page=2#top", callback.Headers.Location!.OriginalString);
        var cookie = Assert.Single(
            callback.Headers.GetValues("Set-Cookie"),
            header => header.StartsWith("__Host-bff=", StringComparison.Ordinal))
            .ToUpperInvariant();
        Assert.Contains("; SECURE", cookie, StringComparison.Ordinal);
        Assert.Contains("; HTTPONLY", cookie, StringComparison.Ordinal);
        Assert.Contains("; SAMESITE=STRICT", cookie, StringComparison.Ordinal);
        Assert.Contains("; PATH=/", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain("DOMAIN=", cookie, StringComparison.Ordinal);
        // persistent: the app-like sign-in survives closing the browser (ADR-0047)
        Assert.Contains("; EXPIRES=", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_session_cookie_holds_the_Moderato_claims_and_only_the_ID_token_and_stays_small()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, Jan);

        var cookie = Assert.Single(browser.Cookies, cookie => cookie.Name == "__Host-bff");
        Assert.True(
            cookie.Value.Length < 4000,
            $"The session cookie is {cookie.Value.Length} characters: it would be split into chunks.");
        var ticket = await app.StoredTicketAsync(browser);
        Assert.Equal(["id_token"], ticket.Properties.GetTokens().Select(token => token.Name));
        Assert.Equal(
            ["sub", "name", "bff_sid", "bff_scheme", "email", "tenant_id", "permission", "permission", "bff_role"],
            ticket.Principal.Claims.Select(claim => claim.Type));
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("evil.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/%0d%0aSet-Cookie:x=y")]
    [InlineData("")]
    public async Task Return_urls_that_are_not_local_paths_return_to_the_root(string target)
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, Jan, Uri.UnescapeDataString(target));

        Assert.Equal("/", callback.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Signed_in_users_go_straight_to_the_return_url()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);

        using var response = await browser.NavigateAsync("/bff/login?returnUrl=%2Faccounts");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/accounts", response.Headers.Location!.OriginalString);
    }
}
