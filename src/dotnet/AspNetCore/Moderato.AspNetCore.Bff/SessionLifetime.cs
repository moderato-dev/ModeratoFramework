using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

// The times of one session, from the settings of its tenant.
internal static class SessionLifetime
{
    private const string SignedInAtItem = ".moderato.bff.signed-in-at";

    public static BffSessionSettings SettingsOf(HttpContext context, ClaimsPrincipal session)
    {
        var settings = context.RequestServices.GetRequiredService<IOptionsMonitor<BffSessionSettings>>();
        return SessionTenants.IsMultiTenant(context) && SessionTenants.TenantOf(context, session) is { } tenant
            ? settings.Get(tenant.ToString())
            : settings.CurrentValue;
    }

    public static void Start(AuthenticationProperties properties, BffSessionSettings settings, DateTimeOffset now)
    {
        // survives closing the browser (ADR-0047); the store entry expires with the ticket
        properties.IsPersistent = true;
        properties.ExpiresUtc = now + settings.IdleTimeout;
        properties.Items[SignedInAtItem] = Text(now);
        properties.Items[BffTicketStore.AbsoluteExpiryItem] = Text(now + settings.AbsoluteLifetime);
    }

    // Also by the settings of now: an admin made the times shorter since the sign-in.
    public static bool IsOver(AuthenticationProperties properties, BffSessionSettings settings, DateTimeOffset now) =>
        Read(properties, BffTicketStore.AbsoluteExpiryItem) is not { } absolute
        || now >= absolute
        || now >= SignedInAt(properties) + settings.AbsoluteLifetime
        || now >= properties.IssuedUtc + settings.IdleTimeout;

    // When it ends without another request.
    public static DateTimeOffset EndOf(
        AuthenticationProperties properties,
        BffSessionSettings settings,
        DateTimeOffset now)
    {
        var idle = now + settings.IdleTimeout;
        return Read(properties, BffTicketStore.AbsoluteExpiryItem) is { } absolute && absolute < idle
            ? absolute
            : idle;
    }

    public static DateTimeOffset? SignedInAt(AuthenticationProperties? properties) => Read(properties, SignedInAtItem);

    public static DateTimeOffset? Read(AuthenticationProperties? properties, string item) =>
        properties?.Items.TryGetValue(item, out var value) == true
        && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time)
            ? time
            : null;

    public static void Write(AuthenticationProperties properties, string item, DateTimeOffset time) =>
        properties.Items[item] = Text(time);

    private static string Text(DateTimeOffset time) => time.ToString("O", CultureInfo.InvariantCulture);
}
