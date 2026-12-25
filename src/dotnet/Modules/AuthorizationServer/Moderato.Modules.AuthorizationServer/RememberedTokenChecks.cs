using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Moderato.Modules.AuthorizationServer;

// Only accepted tokens, per instance of the app, by hash: the cache never holds a usable token.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class RememberedTokenChecks(
    IOptionsMonitor<AuthorizationServerOptions> options,
    TimeProvider time
) : IDisposable
{
    private const int MaximumCount = 10_000;

    private readonly MemoryCache _checks = new(new MemoryCacheOptions { SizeLimit = MaximumCount });

    private TimeSpan Duration => options.CurrentValue.RememberTokenCheckFor!.Value;

    public RememberedTokenCheck? Find(string token, Uri issuer) =>
        _checks.TryGetValue(KeyOf(token, issuer), out Check? check)
        && time.GetUtcNow() < check!.ExpiresAt
        && time.GetUtcNow() < check.CheckedAt + Duration
            ? new RememberedTokenCheck(check.Principal.Clone(), check.TokenId)
            : null;

    // checkedAt: from before the lookup, so a block during the lookup does not add time.
    public void Add(
        string token,
        Uri issuer,
        ClaimsPrincipal principal,
        Guid tokenId,
        DateTimeOffset checkedAt,
        DateTimeOffset expiresAt)
    {
        if (Duration <= TimeSpan.Zero)
            return;

        _checks.Set(
            KeyOf(token, issuer),
            new Check(principal.Clone(), tokenId, checkedAt, expiresAt),
            new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = Duration });
    }

    public void Dispose() => _checks.Dispose();

    private static string KeyOf(string token, Uri issuer) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes($"{issuer}\n{token}")));

    private sealed record Check(
        ClaimsPrincipal Principal,
        Guid TokenId,
        DateTimeOffset CheckedAt,
        DateTimeOffset ExpiresAt
    );
}

internal sealed record RememberedTokenCheck(ClaimsPrincipal Principal, Guid TokenId);
