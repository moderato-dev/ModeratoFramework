using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;
using Moderato.AspNetCore.Bff;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Identity;

// A login that waits for an answer of the person, kept on the server: nobody is signed in with it yet.
internal sealed record PendingLogin
{
    public required string Id { get; init; }

    // Link: who has the address. Merge: the signed-in user, who stays.
    public required Guid UserId { get; init; }

    public string? TenantId { get; init; }

    public required string ReturnUrl { get; init; }

    public PendingLink? Link { get; init; }

    public Guid? MergedUserId { get; init; }

    public string? MergedName { get; init; }

    public TenantId? Tenant => Moderato.MultiTenancy.Primitives.TenantId.TryParse(TenantId, null, out var id)
        ? id
        : null;
}

internal sealed record PendingLink
{
    public required string Scheme { get; init; }

    public required string LoginProvider { get; init; }

    public required string ProviderKey { get; init; }

    public string? ProviderName { get; init; }

    public required string DisplayName { get; init; }

    public required string Email { get; init; }

    // The session that starts when it is linked, and what the provider said.
    public required byte[] Session { get; init; }

    public required byte[] SignIn { get; init; }

    public bool IsCodeNeeded { get; init; }

    public bool IsOldSignInNeeded { get; init; }

    // The person proved a login of somebody else.
    public bool IsOtherAccount { get; init; }

    public string? Code { get; init; }

    public DateTimeOffset CodeExpiresAt { get; init; }

    public UserLoginInfo Login => new(LoginProvider, ProviderKey, ProviderName);
}

// As the steps of the sign-in page: a random id in a cookie, an encrypted entry in the session store.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class PendingLoginStore(
    IDistributedCache cache,
    IDataProtectionProvider dataProtection,
    BffOptions options
)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan CountedFor = TimeSpan.FromHours(1);

    private const string KeyPrefix = "bff:p:";
    private const string CountPrefix = "bff:pc:";
    private const int IdBytes = 32;
    private readonly IDataProtector _protector = dataProtection.CreateProtector("Moderato.Identity.PendingLogin");
    private readonly string _cookieName = $"{options.CookieName}-login";

    public static string NewId() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(IdBytes));

    public async Task<PendingLogin?> ReadAsync(HttpContext context) =>
        context.Request.Cookies[_cookieName] is { Length: > 0 } id
            ? await FindAsync(id, context.RequestAborted)
            : null;

    public async Task<PendingLogin?> FindAsync(string id, CancellationToken ct)
    {
        if (await cache.GetAsync(KeyPrefix + id, ct) is not { } bytes)
            return null;

        try
        {
            return JsonSerializer.Deserialize<PendingLogin>(_protector.Unprotect(bytes));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;   // another key ring or a damaged entry: the person starts again
        }
    }

    public async Task StartAsync(HttpContext context, PendingLogin pending)
    {
        await SaveAsync(pending, context.RequestAborted);
        context.Response.Cookies.Append(_cookieName, pending.Id, CookieOptions());
    }

    public Task SaveAsync(PendingLogin pending, CancellationToken ct) =>
        cache.SetAsync(
            KeyPrefix + pending.Id,
            _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(pending)),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = Lifetime },
            ct);

    public async Task RemoveAsync(HttpContext context, string? id = null)
    {
        if ((id ?? context.Request.Cookies[_cookieName]) is not { Length: > 0 } known)
            return;

        await cache.RemoveAsync(KeyPrefix + known, context.RequestAborted);
        context.Response.Cookies.Delete(_cookieName, CookieOptions());
    }

    // Per user, not per sign-in: starting again gives no new attempts.
    public async Task<bool> TryCountAsync(string what, Guid user, int max, CancellationToken ct)
    {
        var key = $"{CountPrefix}{what}:{user}";
        var count = await cache.GetAsync(key, ct) is [var counted] ? counted : 0;
        if (count >= max)
            return false;

        await cache.SetAsync(
            key,
            [(byte)(count + 1)],
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CountedFor },
            ct);
        return true;
    }

    private static CookieOptions CookieOptions() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        IsEssential = true,
    };
}
