using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;

namespace Moderato.AspNetCore.Bff;

// ADR-0069: the cookie holds only a random id, new at every step; the flow itself is an encrypted entry of the session
// store.
internal sealed class SignInFlowStore(
    IDistributedCache cache,
    IDataProtectionProvider dataProtection,
    BffOptions options,
    TimeProvider time
)
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private const string KeyPrefix = "bff:f:";
    private readonly IDataProtector _protector = dataProtection.CreateProtector("Moderato.Bff.SignInFlow");
    private readonly string _cookieName = $"{options.CookieName}-sign-in";

    public async Task<SignInFlow?> ReadAsync(HttpContext context, CancellationToken ct)
    {
        if (context.Request.Cookies[_cookieName] is not { Length: > 0 } id
            || await cache.GetAsync(KeyPrefix + id, ct) is not { } bytes)
            return null;

        try
        {
            return JsonSerializer.Deserialize<SignInFlow>(_protector.Unprotect(bytes));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;   // another key ring or a damaged entry: the user starts again
        }
    }

    public async Task WriteAsync(HttpContext context, SignInFlow flow, CancellationToken ct)
    {
        await ForgetAsync(context, ct);
        var id = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        await cache.SetAsync(
            KeyPrefix + id,
            _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(flow)),
            new DistributedCacheEntryOptions { AbsoluteExpiration = time.GetUtcNow() + Lifetime },
            ct);
        context.Response.Cookies.Append(_cookieName, id, CookieOptions());
    }

    public async Task RemoveAsync(HttpContext context, CancellationToken ct)
    {
        if (!context.Request.Cookies.ContainsKey(_cookieName))
            return;

        await ForgetAsync(context, ct);
        context.Response.Cookies.Delete(_cookieName, CookieOptions());
    }

    private Task ForgetAsync(HttpContext context, CancellationToken ct) =>
        context.Request.Cookies[_cookieName] is { Length: > 0 } id
            ? cache.RemoveAsync(KeyPrefix + id, ct)
            : Task.CompletedTask;

    private static CookieOptions CookieOptions() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        IsEssential = true,
    };
}
