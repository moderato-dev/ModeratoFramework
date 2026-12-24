using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;

namespace Moderato.AspNetCore.Bff;

// ADR-0064: the cookie carries only a random key. Behind it, each an encrypted entry of its own: the browser session
// and one session per tenant, so two requests that each add a session never overwrite each other's.
internal sealed class BffTicketStore(
    IDistributedCache cache,
    IDataProtectionProvider dataProtection,
    BffOptions options,
    TimeProvider time
) : ITicketStore
{
    internal const string Purpose = "Moderato.Bff.Session";
    internal const string KeyPrefix = "bff:";
    internal const string AbsoluteExpiryItem = ".moderato.bff.absolute-expiry";

    // In the protected sign-in state: the provider's cross-site callback brings no SameSite=Strict cookie.
    internal const string BrowserItem = ".moderato.bff.browser";
    internal const string KeyItem = ".moderato.bff.key";
    internal const string SignInItem = ".moderato.bff.sign-in";

    private readonly IDataProtector _protector = dataProtection.CreateProtector(Purpose);

    public async Task<string> StoreAsync(AuthenticationTicket ticket, HttpContext httpContext, CancellationToken ct)
    {
        var items = ticket.Properties.Items;
        items.Remove(SignInItem, out var signIn);
        items.Remove(BrowserItem, out var browserId);
        items.Remove(KeyItem, out var previousKey);
        var isKeyValid = false;
        if (httpContext.Features.Get<BffBrowserSession>() is { } current)
        {
            (browserId, previousKey, isKeyValid) = (current.BrowserId, current.Key, true);
        }
        else if (previousKey is not null && browserId is not null)
        {
            isKeyValid = (await ReadAsync<KeyEntry>(previousKey, ct))?.Browser == browserId;
        }

        var browser = browserId is null ? null : await ReadAsync<BrowserEntry>(BrowserKey(browserId), ct);
        // Another tab renewed the key since this sign-in began: only the same login may still join, else whoever kept
        // the old key could get in with a login of their own.
        if (browser is null || (!isKeyValid && (signIn is null || !browser.SignIns.Contains(signIn))))
        {
            browserId = NewKey();
            browser = new BrowserEntry([]);
        }

        if (signIn is not null && !browser.SignIns.Contains(signIn))
            browser = browser with { SignIns = [.. browser.SignIns, signIn] };

        var session = SessionTenants.NameOf(httpContext, ticket.Principal);
        if (browser.Sessions?.Contains(session) != true)
            browser = browser with { Sessions = [.. browser.Sessions ?? [], session] };

        var key = NewKey();
        await WriteAsync(SessionKey(browserId!, session), ticket, ct);
        await WriteAsync(BrowserKey(browserId!), browser, ct);
        await WriteAsync(key, new KeyEntry(browserId!, session), ct);
        if (previousKey is not null)
            await cache.RemoveAsync(KeyPrefix + previousKey, ct);
        return key;
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key, HttpContext httpContext, CancellationToken ct)
    {
        if (httpContext.Items.ContainsKey(BffCookieHandler.SigningInItem)
            || await ReadAsync<KeyEntry>(key, ct) is not { } entry)
            return null;

        var session = await SessionTenants.NameOfRequestAsync(httpContext, entry.Session, ct);
        var browser = ReadAsync<BrowserEntry>(BrowserKey(entry.Browser), ct);
        var ticket = ReadAsync(SessionKey(entry.Browser, session), TicketSerializer.Default.Deserialize, ct);
        if (await browser is null)
        {
            await ticket;
            return null;
        }

        httpContext.Features.Set(new BffBrowserSession(key, entry.Browser, session, entry.Session));
        return await ticket;
    }

    public async Task RenewAsync(
        string key,
        AuthenticationTicket ticket,
        HttpContext httpContext,
        CancellationToken ct)
    {
        if (await ReadAsync<KeyEntry>(key, ct) is not { } entry)
        {
            httpContext.Items[BffCookieManager.KeyGoneItem] = true;
            return;
        }

        await WriteAsync(
            SessionKey(entry.Browser, SessionTenants.NameOf(httpContext, ticket.Principal)),
            ticket,
            ct);
    }

    public Task RemoveAsync(string key, HttpContext httpContext, CancellationToken ct) =>
        EndSessionAsync(httpContext, ct);

    public Task EndSessionAsync(HttpContext httpContext, CancellationToken ct) =>
        httpContext.Features.Get<BffBrowserSession>() is { } current
            ? cache.RemoveAsync(KeyPrefix + SessionKey(current.BrowserId, current.Session), ct)
            : Task.CompletedTask;

    // Without the browser entry no key and no pending sign-in reaches the sessions of the other tenants any more.
    public async Task EndBrowserAsync(HttpContext httpContext, CancellationToken ct)
    {
        if (httpContext.Features.Get<BffBrowserSession>() is not { } current)
            return;

        await cache.RemoveAsync(KeyPrefix + BrowserKey(current.BrowserId), ct);
        await cache.RemoveAsync(KeyPrefix + current.Key, ct);
        await EndSessionAsync(httpContext, ct);
    }

    public async Task<bool> HasSessionAsync(HttpContext httpContext, string session, CancellationToken ct) =>
        httpContext.Features.Get<BffBrowserSession>() is { } current
        && await cache.GetAsync(KeyPrefix + SessionKey(current.BrowserId, session), ct) is not null;

    // The tenants this browser has a session in now.
    public async Task<IReadOnlyList<string>> SessionsAsync(HttpContext httpContext, CancellationToken ct)
    {
        if (httpContext.Features.Get<BffBrowserSession>() is not { } current
            || await ReadAsync<BrowserEntry>(BrowserKey(current.BrowserId), ct) is not { Sessions: { } known })
            return [];

        var open = new List<string>();
        foreach (var session in known)
        {
            if (await HasSessionAsync(httpContext, session, ct))
                open.Add(session);
        }

        return open;
    }

    // The session that answers a request naming no tenant, in an app that keeps the tenant in the session.
    public Task ChooseAsync(HttpContext httpContext, string session, CancellationToken ct)
    {
        var current = httpContext.Features.GetRequiredFeature<BffBrowserSession>();
        return WriteAsync(current.Key, new KeyEntry(current.BrowserId, session), ct);
    }

    Task<string> ITicketStore.StoreAsync(AuthenticationTicket ticket) => throw NeedsRequest();

    Task ITicketStore.RenewAsync(string key, AuthenticationTicket ticket) => throw NeedsRequest();

    Task<AuthenticationTicket?> ITicketStore.RetrieveAsync(string key) => throw NeedsRequest();

    Task ITicketStore.RemoveAsync(string key) => throw NeedsRequest();

    private static NotSupportedException NeedsRequest() =>
        new("The tenant of the request picks the session: use the overload with the HttpContext.");

    private static string NewKey() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    private static string BrowserKey(string browserId) => $"b:{browserId}";

    private static string SessionKey(string browserId, string session) => $"s:{browserId}:{session}";

    private Task WriteAsync<T>(string key, T entry, CancellationToken ct) => cache.SetAsync(
        KeyPrefix + key,
        _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(entry)),
        new DistributedCacheEntryOptions
        {
            SlidingExpiration = options.IdleTimeout,
            AbsoluteExpiration = time.GetUtcNow() + options.AbsoluteLifetime,
        },
        ct);

    private Task WriteAsync(string key, AuthenticationTicket ticket, CancellationToken ct)
    {
        var entry = new DistributedCacheEntryOptions { SlidingExpiration = options.IdleTimeout };
        if (AbsoluteExpiry(ticket) is { } absolute)
        {
            var remaining = absolute - time.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
                return cache.RemoveAsync(KeyPrefix + key, ct);   // a past AbsoluteExpiration would throw

            entry.AbsoluteExpiration = absolute;
            if (remaining < options.IdleTimeout)
                entry.SlidingExpiration = remaining;
        }

        return cache.SetAsync(
            KeyPrefix + key,
            _protector.Protect(TicketSerializer.Default.Serialize(ticket)),
            entry,
            ct);
    }

    private Task<T?> ReadAsync<T>(string key, CancellationToken ct)
        where T : class =>
        ReadAsync(key, bytes => JsonSerializer.Deserialize<T>(bytes), ct);

    private async Task<T?> ReadAsync<T>(string key, Func<byte[], T?> deserialize, CancellationToken ct)
        where T : class
    {
        if (await cache.GetAsync(KeyPrefix + key, ct) is not { } bytes)
            return null;

        try
        {
            return deserialize(_protector.Unprotect(bytes));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;   // another key ring, a damaged entry, or one of an older version: no session
        }
    }

    private static DateTimeOffset? AbsoluteExpiry(AuthenticationTicket ticket) =>
        ticket.Properties.Items.TryGetValue(AbsoluteExpiryItem, out var value)
        && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiry)
            ? expiry
            : null;

    private sealed record KeyEntry(string Browser, string Session);

    private sealed record BrowserEntry(IReadOnlyList<string> SignIns)
    {
        // Ended ones too; an entry of an older version has none.
        public IReadOnlyList<string>? Sessions { get; init; }
    }
}

// What the cookie of this request leads to; Session = the tenant the request picked, Chosen = the last one signed in
// to.
internal sealed record BffBrowserSession(
    string Key,
    string BrowserId,
    string Session,
    string Chosen
);
