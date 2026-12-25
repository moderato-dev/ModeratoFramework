using System.Net;
using Microsoft.AspNetCore.WebUtilities;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>A sign-out at the identity provider ends the sessions of the app: OpenID Connect Back-Channel Logout (the
/// provider's server) and Front-Channel Logout (a frame in the browser).</summary>
public sealed class SigningOutAtTheProvider
{
    private static readonly FakeOidcUser Jan = new("u-1", "Jan")
    {
        TenantId = Guid.Parse(TestTenants.Acme),
        Roles = ["auditor"],
    };

    [Fact]
    public async Task A_logout_token_of_a_session_ends_that_session_only()
    {
        await using var app = await BffApp.StartAsync();
        using var phone = await app.SignedInBrowserAsync(Jan);
        using var laptop = await app.SignedInBrowserAsync(Jan);

        using var response = await LogOutAsync(app, app.IdentityProvider.LogoutToken(Jan.Id, SessionOf(app, 0)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Null(await phone.PermissionsAsync());
        Assert.NotNull(await laptop.PermissionsAsync());
    }

    [Fact]
    public async Task A_logout_token_without_a_session_ends_all_sessions_of_the_user_and_not_later_ones()
    {
        await using var app = await BffApp.StartAsync();
        using var phone = await app.SignedInBrowserAsync(Jan);
        using var laptop = await app.SignedInBrowserAsync(Jan);
        using var other = await app.SignedInBrowserAsync(new FakeOidcUser("u-2", "Eva") { TenantId = Jan.TenantId });

        using var response = await LogOutAsync(app, app.IdentityProvider.LogoutToken(Jan.Id));
        app.Time.Advance(TimeSpan.FromSeconds(1));
        using var again = await app.SignedInBrowserAsync(Jan);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await phone.PermissionsAsync());
        Assert.Null(await laptop.PermissionsAsync());
        Assert.NotNull(await other.PermissionsAsync());
        Assert.NotNull(await again.PermissionsAsync());
    }

    [Fact]
    public async Task The_same_logout_token_works_once()
    {
        await using var app = await BffApp.StartAsync();
        var token = app.IdentityProvider.LogoutToken(Jan.Id);
        using var first = await LogOutAsync(app, token);
        app.Time.Advance(TimeSpan.FromSeconds(1));
        using var later = await app.SignedInBrowserAsync(Jan);

        app.Time.Advance(TimeSpan.FromSeconds(1));
        using var replay = await LogOutAsync(app, token);

        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.NotNull(await later.PermissionsAsync());
    }

    [Fact]
    public async Task An_old_or_forged_token_ends_nothing()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);
        var old = app.IdentityProvider.LogoutToken(Jan.Id);
        app.Time.Advance(TimeSpan.FromMinutes(6));
        await using var elsewhere = await BffApp.StartAsync();
        elsewhere.Time.Advance(TimeSpan.FromMinutes(6));
        var otherKey = elsewhere.IdentityProvider.LogoutToken(Jan.Id);

        foreach (var token in new[] { old, otherKey, "no-token", "" })
        {
            using var response = await LogOutAsync(app, token);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("invalid_request", (await response.JsonAsync()).GetProperty("error").GetString());
        }

        Assert.NotNull(await browser.PermissionsAsync());
    }

    [Fact]
    public async Task An_ID_token_is_no_logout_token()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);
        var ticket = await app.StoredTicketAsync(browser);
        var idToken = ticket.Properties.Items[".Token.id_token"]!;

        using var response = await LogOutAsync(app, idToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await browser.PermissionsAsync());
    }

    [Fact]
    public async Task The_front_channel_ends_the_session_without_the_cookie_of_the_app()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);
        using var frame = app.CreateBrowser();

        using var unknown = await frame.NavigateAsync(FrontChannel(app.IdentityProvider.Issuer, "unknown"));
        using var otherIssuer = await frame.NavigateAsync(FrontChannel("https://evil.test", SessionOf(app, 0)));
        Assert.NotNull(await browser.PermissionsAsync());
        using var response = await frame.NavigateAsync(FrontChannel(app.IdentityProvider.Issuer, SessionOf(app, 0)));

        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, otherIssuer.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await browser.PermissionsAsync());
    }

    private static string SessionOf(BffApp app, int index) => app.IdentityProvider.SessionsOf(Jan.Id)[index];

    private static string FrontChannel(string issuer, string session) => QueryHelpers.AddQueryString(
        BffDefaults.FrontChannelLogoutPath,
        new Dictionary<string, string?> { ["iss"] = issuer, ["sid"] = session });

    private static Task<HttpResponseMessage> LogOutAsync(BffApp app, string token) => app.PostFromProviderAsync(
        BffDefaults.BackChannelLogoutPath,
        new Dictionary<string, string> { ["logout_token"] = token });
}
