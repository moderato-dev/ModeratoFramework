using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

// What the BFF keeps of a sign-in at the provider, next to the sessions and encrypted as they are: the refresh token
// (no session renewal ever writes it), and which sessions one sign-in at the provider gave.
internal sealed class ProviderSessionStore(
    IDistributedCache cache,
    IDataProtectionProvider dataProtection,
    IOptionsMonitor<BffSessionSettings> settings,
    TimeProvider time
)
{
    // Also the pause after a provider that did not answer.
    public static readonly TimeSpan CheckLease = TimeSpan.FromMinutes(1);

    private const string KeyPrefix = "bff:p:";

    private readonly IDataProtector _protector = dataProtection.CreateProtector("Moderato.Bff.ProviderSession");
    private readonly ConcurrentDictionary<string, byte> _checking = new(StringComparer.Ordinal);

    public Task KeepTokensAsync(string sessionId, ProviderTokens tokens, CancellationToken ct) =>
        WriteAsync(TokensKey(sessionId), tokens, tokens.ExpiresAt, ct);

    public Task<ProviderTokens?> FindTokensAsync(string sessionId, CancellationToken ct) =>
        ReadAsync<ProviderTokens>(TokensKey(sessionId), ct);

    // The sessions ended here. The others of the same sign-in at the provider stay.
    public async Task ForgetAsync(IEnumerable<string> sessionIds, CancellationToken ct)
    {
        foreach (var id in sessionIds)
        {
            if (await FindTokensAsync(id, ct) is not { } tokens)
                continue;

            await cache.RemoveAsync(TokensKey(id), ct);
            if (tokens.Session is { } session
                && await ReadAsync<string[]>(ProviderKey(session), ct) is { } known)
                await WriteSessionsAsync(session, [.. known.Where(other => other != id)], ct);
        }
    }

    // False: another request or instance is asking the provider now, or it did not answer a moment ago.
    public async Task<bool> TryBeginCheckAsync(string sessionId, CancellationToken ct)
    {
        if (!_checking.TryAdd(sessionId, 0))
            return false;

        var isBegun = false;
        try
        {
            if (await cache.GetAsync(LeaseKey(sessionId), ct) is null)
            {
                await WriteAsync(LeaseKey(sessionId), true, time.GetUtcNow() + CheckLease, ct);
                isBegun = true;
            }
        }
        finally
        {
            if (!isBegun)
                _checking.TryRemove(sessionId, out _);
        }

        return isBegun;
    }

    public async Task EndCheckAsync(string sessionId, bool isAnswered, CancellationToken ct)
    {
        _checking.TryRemove(sessionId, out _);
        if (isAnswered)
            await cache.RemoveAsync(LeaseKey(sessionId), ct);
    }

    // No entry any more = signed out at the provider: a logout then never has to store what nobody signed in with.
    public async Task AddSessionAsync(string providerSession, string sessionId, CancellationToken ct)
    {
        var known = await ReadAsync<string[]>(ProviderKey(providerSession), ct) ?? [];
        await WriteSessionsAsync(providerSession, [.. known, sessionId], ct);
    }

    public async Task<bool> IsOpenAsync(string providerSession, CancellationToken ct) =>
        await cache.GetAsync(ProviderKey(providerSession), ct) is not null;

    // Returns the IDs of the sessions that ended.
    public async Task<IReadOnlyList<string>> EndAsync(string providerSession, CancellationToken ct)
    {
        var sessions = await ReadAsync<string[]>(ProviderKey(providerSession), ct) ?? [];
        await cache.RemoveAsync(ProviderKey(providerSession), ct);
        return sessions;
    }

    // No list of a user's sessions: a cache cannot search, and adding to a list races. The time is one write.
    public Task EndAllOfUserAsync(string providerUser, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        return WriteAsync(UserKey(providerUser), now, now + settings.CurrentValue.AbsoluteLifetime, ct);
    }

    public async Task<bool> IsUserEndedSinceAsync(
        string providerUser,
        DateTimeOffset? signedInAt,
        CancellationToken ct) =>
        await cache.GetAsync(UserKey(providerUser), ct) is { } bytes
        && (Read<DateTimeOffset?>(bytes) is not { } endedAt || signedInAt is null || signedInAt <= endedAt);

    // False: seen before, a replay.
    public async Task<bool> TryUseLogoutTokenAsync(string tokenId, TimeSpan validFor, CancellationToken ct)
    {
        if (await cache.GetAsync(LogoutTokenKey(tokenId), ct) is not null)
            return false;

        await WriteAsync(LogoutTokenKey(tokenId), true, time.GetUtcNow() + validFor, ct);
        return true;
    }

    private static string TokensKey(string sessionId) => $"{KeyPrefix}t:{sessionId}";

    private static string LeaseKey(string sessionId) => $"{KeyPrefix}l:{sessionId}";

    private static string ProviderKey(string providerSession) => $"{KeyPrefix}s:{Hash(providerSession)}";

    private static string UserKey(string providerUser) => $"{KeyPrefix}u:{Hash(providerUser)}";

    private static string LogoutTokenKey(string tokenId) => $"{KeyPrefix}j:{Hash(tokenId)}";

    private static string Hash(string value) =>
        WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    // As long as any session can last: a tenant with shorter ones must not end those of another.
    private Task WriteSessionsAsync(string providerSession, string[] sessionIds, CancellationToken ct) =>
        sessionIds.Length == 0
            ? cache.RemoveAsync(ProviderKey(providerSession), ct)
            : WriteAsync(
                ProviderKey(providerSession),
                sessionIds,
                time.GetUtcNow() + settings.CurrentValue.AbsoluteLifetime,
                ct);

    private Task WriteAsync<T>(string key, T value, DateTimeOffset expiresAt, CancellationToken ct) =>
        expiresAt <= time.GetUtcNow()
            ? cache.RemoveAsync(key, ct)   // a past expiration would throw
            : cache.SetAsync(
                key,
                _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(value)),
                new DistributedCacheEntryOptions { AbsoluteExpiration = expiresAt },
                ct);

    private async Task<T?> ReadAsync<T>(string key, CancellationToken ct) =>
        await cache.GetAsync(key, ct) is { } bytes ? Read<T>(bytes) : default;

    private T? Read<T>(byte[] bytes)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(_protector.Unprotect(bytes));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return default;   // another key ring or a damaged entry
        }
    }
}

// RefreshToken: null when the provider gives none. User: issuer and subject of the sign-in. Session: its sid there.
// IdToken: of the last refresh, for an instance that did not do it.
internal sealed record ProviderTokens(
    string? RefreshToken,
    string User,
    DateTimeOffset CheckedAt,
    DateTimeOffset ExpiresAt
)
{
    public string? Session { get; init; }

    public string? IdToken { get; init; }
}
