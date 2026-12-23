using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;

namespace Moderato.AspNetCore.Bff;

// ADR-0047: the cookie carries only a random session key; the encrypted ticket stays on the server.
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

    private readonly IDataProtector _protector = dataProtection.CreateProtector(Purpose);

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        await RenewAsync(key, ticket);
        return key;
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        var entry = new DistributedCacheEntryOptions { SlidingExpiration = options.IdleTimeout };
        if (AbsoluteExpiry(ticket) is { } absolute)
        {
            var remaining = absolute - time.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
                return cache.RemoveAsync(KeyPrefix + key);   // a past AbsoluteExpiration would throw

            entry.AbsoluteExpiration = absolute;
            if (remaining < options.IdleTimeout)
                entry.SlidingExpiration = remaining;
        }

        var bytes = _protector.Protect(TicketSerializer.Default.Serialize(ticket));
        return cache.SetAsync(KeyPrefix + key, bytes, entry);
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var bytes = await cache.GetAsync(KeyPrefix + key);
        if (bytes is null)
            return null;

        try
        {
            return TicketSerializer.Default.Deserialize(_protector.Unprotect(bytes));
        }
        catch (CryptographicException)
        {
            return null;   // another key ring or a damaged entry: no session
        }
    }

    public Task RemoveAsync(string key) => cache.RemoveAsync(KeyPrefix + key);

    private static DateTimeOffset? AbsoluteExpiry(AuthenticationTicket ticket) =>
        ticket.Properties.Items.TryGetValue(AbsoluteExpiryItem, out var value)
        && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiry)
            ? expiry
            : null;
}
