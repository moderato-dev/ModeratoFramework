using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;
using Moderato.AspNetCore.Bff;

namespace Moderato.Modules.AuthorizationServer;

// A client that waits for the user's answer, kept in the session store. The sign-in page knows it by the ID that is
// added to the address of the request; that address without the ID must be the same when the browser comes back.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class PendingConnections(
    IServiceProvider services,
    IDataProtectionProvider dataProtection
)
{
    private const string KeyPrefix = "connect:";
    private const string Parameter = "&moderato_connection=";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private readonly IDistributedCache _cache = BffHostApplicationBuilderExtensions.SessionCache(services);
    private readonly IDataProtector _protector =
        dataProtection.CreateProtector("Moderato.AuthorizationServer.PendingConnection");

    // The address, from the path base on, and the ID when it has one.
    public static (string Url, string? Id) Split(string url)
    {
        var at = url.LastIndexOf(Parameter, StringComparison.Ordinal);
        return at < 0 || url.AsSpan(at + 1).Contains('&')
            ? (url, null)
            : (url[..at], url[(at + Parameter.Length)..]);
    }

    public static (string Url, string? Id) Split(HttpRequest request) =>
        Split($"{request.Path.ToUriComponent()}{request.QueryString.ToUriComponent()}");

    // Returns the address with the new ID.
    public async Task<string> AddAsync(PendingConnection connection, CancellationToken ct)
    {
        var id = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        await WriteAsync(id, connection, ct);
        return $"{connection.Url}{Parameter}{id}";
    }

    public Task WriteAsync(string id, PendingConnection connection, CancellationToken ct) => _cache.SetAsync(
        KeyPrefix + id,
        _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(connection)),
        new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = Lifetime },
        ct);

    public async Task<PendingConnection?> FindAsync(string id, string url, CancellationToken ct)
    {
        if (await _cache.GetAsync(KeyPrefix + id, ct) is not { } bytes)
            return null;

        try
        {
            return JsonSerializer.Deserialize<PendingConnection>(_protector.Unprotect(bytes)) is { } connection
                && connection.Url == url
                    ? connection
                    : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;   // another key ring or a damaged entry: the user is asked again
        }
    }

    public Task RemoveAsync(string id, CancellationToken ct) => _cache.RemoveAsync(KeyPrefix + id, ct);
}

// Consent null: the user first picks the tenant.
internal sealed record PendingConnection(string Url, PendingConsent? Consent = null);

internal sealed record PendingConsent(
    ConsentOwner Owner,
    string ClientId,
    string? RedirectUri,
    IReadOnlyList<string> Asked
)
{
    // Null: no answer yet.
    public ConsentAnswer? Answer { get; init; }
}

// Granted null: the user refused.
internal sealed record ConsentAnswer(IReadOnlyList<string>? Granted);
