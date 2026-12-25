using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// The session lives server side (ADR-0047): the cookie holds a key, the keyed cache holds the encrypted ticket.
/// </summary>
public sealed class StoringTheSession
{
    private static readonly FakeOidcUser Jan = new("u-1", "Jan")
    {
        Tenant = "acme",
        TenantId = Guid.Parse(TestTenants.Acme),
        Roles = ["auditor"],
    };

    [Fact]
    public async Task The_cookie_carries_only_the_session_key()
    {
        var sessions = new FakeTimeCache(new FakeTimeProvider());
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddKeyedSingleton<IDistributedCache>(
                BffDefaults.SessionStoreKey,
                sessions));

        using var browser = await app.SignedInBrowserAsync(Jan);

        var cookie = Assert.Single(browser.Cookies, cookie => cookie.Name == "__Host-bff");
        // The key, the browser session, the session of the tenant; the tokens and the session at the provider.
        Assert.Equal(5, sessions.Keys.Count);
        Assert.True(cookie.Value.Length < 400, "a key, not a ticket");
        Assert.DoesNotContain("u-1", cookie.Value, StringComparison.Ordinal);
        Assert.NotNull(cookie.Expires);
    }

    [Fact]
    public async Task The_stored_ticket_is_encrypted()
    {
        var sessions = new FakeTimeCache(new FakeTimeProvider());
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddKeyedSingleton<IDistributedCache>(
                BffDefaults.SessionStoreKey,
                sessions));

        using var browser = await app.SignedInBrowserAsync(Jan);

        var stored = string.Concat(sessions.Values.Select(Encoding.Latin1.GetString));
        Assert.DoesNotContain("u-1", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("Jan", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("id_token", stored, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_session_store_does_not_use_the_apps_own_cache()
    {
        var appCache = new FakeTimeCache(new FakeTimeProvider());
        var sessions = new FakeTimeCache(new FakeTimeProvider());
        await using var app = await BffApp.StartAsync(arrange: builder =>
        {
            builder.Services.AddSingleton<IDistributedCache>(appCache);
            builder.Services.AddKeyedSingleton<IDistributedCache>(BffDefaults.SessionStoreKey, sessions);
        });

        using var browser = await app.SignedInBrowserAsync(Jan);

        Assert.Empty(appCache.Keys);
        Assert.All(sessions.Keys, key => Assert.StartsWith("bff:", key, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Every_sign_in_gets_a_new_session_key()
    {
        var sessions = new FakeTimeCache(new FakeTimeProvider());
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddKeyedSingleton<IDistributedCache>(
                BffDefaults.SessionStoreKey,
                sessions));

        using var first = await app.SignedInBrowserAsync(Jan);
        using var second = await app.SignedInBrowserAsync(Jan);

        // "bff:" + 256 bits, base64url
        Assert.Equal(
            2,
            sessions.Keys.Count(
                key => key.Length == 4 + 43 && !key[4..].Contains(':', StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Logout_removes_the_stored_session()
    {
        var sessions = new FakeTimeCache(new FakeTimeProvider());
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddKeyedSingleton<IDistributedCache>(
                BffDefaults.SessionStoreKey,
                sessions));
        using var browser = await app.SignedInBrowserAsync(Jan);
        using var user = await browser.FetchAsync("/bff/user");
        var logoutUrl = System.Text.Json.JsonElement.Parse(
            await user.Content.ReadAsStringAsync(
                TestContext.Current.CancellationToken)).GetProperty("logoutUrl").GetString()!;

        using var logout = await browser.NavigateAsync(logoutUrl + "&returnUrl=%2F");

        Assert.DoesNotContain(sessions.Keys, IsSession);
    }

    [Fact]
    public async Task An_entry_that_does_not_decrypt_is_no_session_not_an_error()
    {
        var sessions = new FakeTimeCache(new FakeTimeProvider());
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddKeyedSingleton<IDistributedCache>(
                BffDefaults.SessionStoreKey,
                sessions));
        using var browser = await app.SignedInBrowserAsync(Jan);
        foreach (var key in sessions.Keys.ToList())
        {
            await sessions.SetAsync(
                key,
                [1, 2, 3, 4],
                new DistributedCacheEntryOptions(),
                TestContext.Current.CancellationToken);
        }

        using var response = await browser.FetchAsync("/bff/user");

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Renewing_a_session_after_its_absolute_expiry_removes_the_entry()
    {
        var time = new FakeTimeProvider();
        var sessions = new FakeTimeCache(time);
        var store = new BffTicketStore(sessions, new EphemeralDataProtectionProvider(), new DefaultSettings(), time);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity("test")),
            new AuthenticationProperties(),
            "cookie");
        ticket.Properties.Items[BffTicketStore.AbsoluteExpiryItem] = time.GetUtcNow().AddHours(1).ToString(
            "O",
            System.Globalization.CultureInfo.InvariantCulture);
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        var ct = TestContext.Current.CancellationToken;
        var key = await store.StoreAsync(ticket, context, ct);

        time.Advance(TimeSpan.FromHours(2));
        await store.RenewAsync(key, ticket, context, ct);

        Assert.DoesNotContain(sessions.Keys, IsSession);
    }

    [Fact]
    public async Task A_renewed_session_still_expires_90_days_after_the_sign_in()
    {
        var sessions = new FakeTimeCache(new FakeTimeProvider());
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddKeyedSingleton<IDistributedCache>(
                BffDefaults.SessionStoreKey,
                sessions));
        var expiry = app.Time.GetUtcNow().AddDays(90);
        using var browser = await app.SignedInBrowserAsync(Jan);
        var session = Assert.Single(sessions.Keys, IsSession);
        var issued = (await app.StoredTicketAsync(browser)).Properties.IssuedUtc;
        Assert.Equal(expiry, sessions.AbsoluteExpirationOf(session));

        app.Time.Advance(TimeSpan.FromDays(20));   // past half the idle timeout: this request renews the session
        using var response = await browser.FetchAsync("/bff/user");

        Assert.NotEqual(issued, (await app.StoredTicketAsync(browser)).Properties.IssuedUtc);
        Assert.Equal(expiry, sessions.AbsoluteExpirationOf(session));
    }

    [Fact]
    public async Task Signing_in_again_in_the_same_browser_removes_the_old_key()
    {
        var time = new FakeTimeProvider();
        var sessions = new FakeTimeCache(time);
        var store = new BffTicketStore(sessions, new EphemeralDataProtectionProvider(), new DefaultSettings(), time);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity("test")),
            new AuthenticationProperties(),
            "cookie");
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        var ct = TestContext.Current.CancellationToken;
        var oldKey = await store.StoreAsync(ticket, context, ct);
        await store.RetrieveAsync(oldKey, context, ct);   // the browser sends its cookie along with the new sign-in

        var newKey = await store.StoreAsync(ticket, context, ct);

        Assert.DoesNotContain(BffTicketStore.KeyPrefix + oldKey, sessions.Keys);
        Assert.Contains(BffTicketStore.KeyPrefix + newKey, sessions.Keys);
        Assert.Single(sessions.Keys, IsSession);
    }

    private static bool IsSession(string key) => key.StartsWith("bff:s:", StringComparison.Ordinal);

    private sealed class DefaultSettings : Microsoft.Extensions.Options.IOptionsMonitor<BffSessionSettings>
    {
        public BffSessionSettings CurrentValue { get; } = new();

        public BffSessionSettings Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<BffSessionSettings, string?> listener) => null;
    }
}
