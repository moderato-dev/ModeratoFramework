using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// Logout through the <c>logoutUrl</c> of <c>/bff/user</c> plus <c>&amp;returnUrl=</c>, as the shell navigates to it.
/// </summary>
public sealed class SigningOut
{
    private static readonly FakeOidcUser Jan = new("u-1", "Jan")
    {
        Tenant = "acme",
        TenantId = Guid.Parse(TestTenants.Acme),
        Roles = ["auditor"],
    };

    [Fact]
    public async Task Logout_without_the_session_id_is_rejected_and_keeps_the_session()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);

        using var response = await browser.NavigateAsync("/bff/logout?returnUrl=%2F");
        using var user = await browser.FetchAsync("/bff/user");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.LogoutSessionMismatch);
        Assert.Equal(HttpStatusCode.OK, user.StatusCode);
    }

    [Fact]
    public async Task Logout_with_another_session_id_is_rejected()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);

        using var response = await browser.NavigateAsync("/bff/logout?sid=guessed&returnUrl=%2F");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.LogoutSessionMismatch);
    }

    [Fact]
    public async Task Logout_ends_the_session_and_redirects_to_the_end_session_endpoint_with_the_id_token_hint()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);

        using var response = await browser.NavigateAsync(await LogoutUrlAsync(browser) + "&returnUrl=%2Fbye");
        using var user = await browser.FetchAsync("/bff/user");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal(
            app.IdentityProvider.EndSessionEndpoint.GetLeftPart(UriPartial.Path),
            location.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.NotEmpty(query["id_token_hint"].ToString());
        Assert.Equal(BffApp.ClientId, query["client_id"].ToString());
        Assert.Equal("https://app.test/bff/signout-callback-oidc", query["post_logout_redirect_uri"].ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, user.StatusCode);
    }

    [Fact]
    public async Task Without_tenants_logout_leaves_nothing_behind()
    {
        var sessions = new FakeTimeCache(new Microsoft.Extensions.Time.Testing.FakeTimeProvider());
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddKeyedSingleton<IDistributedCache>(
                BffDefaults.SessionStoreKey,
                sessions),
            isMultiTenant: false);
        using var browser = await app.SignedInBrowserAsync(Jan);
        using var accounts = await browser.FetchAsync("/accounts");

        using var response = await browser.NavigateAsync(await LogoutUrlAsync(browser) + "&returnUrl=%2Fbye");

        Assert.Equal(HttpStatusCode.OK, accounts.StatusCode);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
        Assert.Empty(sessions.Keys);
    }

    [Fact]
    public async Task After_the_identity_provider_signs_out_the_browser_returns_to_the_return_url()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);
        using var logout = await browser.NavigateAsync(await LogoutUrlAsync(browser) + "&returnUrl=%2Fbye");
        var back = app.IdentityProvider.EndSession(logout.Headers.Location!);

        using var response = await browser.NavigateAsync(back.ToString());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/bye", response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("%2Fbye", "/bye")]
    [InlineData("https%3A%2F%2Fevil.example", "/")]
    public async Task Logout_without_a_session_returns_to_the_local_return_url(
        string escapedReturnPath,
        string expected)
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.NavigateAsync("/bff/logout?sid=x&returnUrl=" + escapedReturnPath);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(expected, response.Headers.Location!.OriginalString);
    }

    private static async Task<string> LogoutUrlAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/bff/user");
        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.GetProperty("logoutUrl").GetString()!;
    }
}
