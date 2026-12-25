using System.Net;
using System.Text.Json;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>The web app covers the screen after <c>LockAfter</c>; a new sign-in uncovers it. The session goes on
/// behind it.</summary>
public sealed class UnlockingTheScreen
{
    private static readonly string Unlock =
        $"/bff/login?returnUrl={Uri.EscapeDataString(BffDefaults.UnlockedPath)}";

    [Fact]
    public async Task The_screen_does_not_lock_unless_the_app_sets_a_time()
    {
        await using var off = await BffApp.StartAsync();
        await using var on = await BffApp.StartAsync(
            new Dictionary<string, string?> { ["Moderato:Bff:Session:LockAfter"] = "00:15:00" });
        using var unlocked = await off.SignedInBrowserAsync(Jan());
        using var locking = await on.SignedInBrowserAsync(Jan());

        Assert.False((await UserAsync(unlocked)).TryGetProperty("lockAfterSeconds", out _));
        Assert.Equal(900, (await UserAsync(locking)).GetProperty("lockAfterSeconds").GetInt32());
    }

    [Fact]
    public async Task Unlocking_asks_the_provider_for_the_credentials_although_there_is_a_session()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan());

        using var ordinary = await browser.NavigateAsync("/bff/login?returnUrl=%2Fbff%2Fsigned-in");
        using var unlock = await browser.NavigateAsync(Unlock);

        Assert.Equal("/bff/signed-in", ordinary.Headers.Location!.OriginalString);
        Assert.Contains("prompt=login", unlock.Headers.Location!.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_page_can_see_that_the_user_signed_in_again()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan());
        app.Time.Advance(TimeSpan.FromMinutes(20));
        var locked = (await UserAsync(browser)).GetProperty("signedInSecondsAgo").GetInt32();

        using var signIn = await app.SignInAsync(browser, Jan(), BffDefaults.UnlockedPath);

        Assert.Equal(BffDefaults.UnlockedPath, signIn.Headers.Location!.OriginalString);
        Assert.Equal((1200, 0), (locked, (await UserAsync(browser)).GetProperty("signedInSecondsAgo").GetInt32()));
    }

    [Theory]
    [InlineData("u-1", true)]
    [InlineData("u-2", false)]
    public async Task Only_the_same_user_keeps_the_sessions_in_other_tenants(string subject, bool isKept)
    {
        await using var app = await BffApp.StartAsync(tenants: tenants => tenants.UseSessionChoice());
        using var browser = await app.SignedInBrowserAsync(Jan(TestTenants.Globex));
        using var acme = await app.SignInAsync(browser, Jan(), tenant: TestTenants.Acme);

        using var unlock = await app.SignInAsync(browser, Jan(subject: subject), BffDefaults.UnlockedPath);
        using var globex = await browser.NavigateAsync($"/bff/login?tenant={TestTenants.Globex}&returnUrl=%2Faccounts");

        Assert.Equal(subject, (await UserAsync(browser)).GetProperty("sub").GetString());
        Assert.Equal(isKept, globex.Headers.Location!.OriginalString == "/accounts");
    }

    [Theory]
    [InlineData("/t/acme/orders", "/t/acme/orders")]
    [InlineData("https://evil.test/", "/")]
    public async Task An_installed_app_goes_back_to_its_page(string to, string expected)
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan());
        var target = $"{BffDefaults.UnlockedPath}&to={Uri.EscapeDataString(to)}";

        using var signIn = await app.SignInAsync(browser, Jan(), target);
        using var back = await browser.NavigateAsync(signIn.Headers.Location!.OriginalString);

        Assert.Equal((HttpStatusCode.Redirect, expected), (back.StatusCode, back.Headers.Location!.OriginalString));
    }

    private static FakeOidcUser Jan(string tenant = TestTenants.Acme, string subject = "u-1") =>
        new(subject, subject) { TenantId = Guid.Parse(tenant), Roles = ["auditor"] };

    private static async Task<JsonElement> UserAsync(Browser browser)
    {
        using var response = await browser.FetchAsync(BffDefaults.UserPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }
}
