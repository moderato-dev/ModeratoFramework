using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;
using ClientSettings = OpenIddict.Abstractions.OpenIddictConstants.Settings.TokenLifetimes;

namespace Moderato.Modules.AuthorizationServer;

// Every new access or refresh token: the user is still welcome, the application may still have its permission groups,
// no level's maximum lifetime is passed, and an AI product is still let in.
[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class LimitTokens(
    IOpenIddictApplicationManager applications,
    ConnectedUsers users,
    PermissionGroups groups,
    TokenLifetimes lifetimes,
    McpClientAccess access,
    TimeProvider time
) : IOpenIddictServerHandler<OpenIddictServerEvents.HandleTokenRequestContext>
{
    public async ValueTask HandleAsync(OpenIddictServerEvents.HandleTokenRequestContext context)
    {
        var ct = context.Transaction.GetHttpRequest()!.HttpContext.RequestAborted;
        if (context.Principal is not { } principal || await users.FindAsync(principal, ct) is null)
        {
            context.Reject(Errors.InvalidGrant, "The user can no longer use the app.");
            return;
        }

        var tenantId = principal.FindFirst(users.TenantClaimType)?.Value;
        var maximum = lifetimes.MaximumFor(tenantId);
        var connectedAt = DateTimeOffset.FromUnixTimeSeconds(
            long.Parse(
                principal.FindFirst(ConnectSignedInUser.ConnectedAtClaimType)!.Value,
                CultureInfo.InvariantCulture));
        var remaining = connectedAt + maximum.RefreshToken - time.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
        {
            context.Reject(Errors.InvalidGrant, "The connection has reached its maximum lifetime.");
            return;
        }

        var application = await applications.FindByClientIdAsync(context.ClientId!, ct);
        var properties = await applications.GetPropertiesAsync(application!, ct);
        if (McpClient.In(context.ClientId!, properties) is { } client && !access.IsAllowed(client, tenantId))
        {
            context.Reject(Errors.InvalidGrant, "The app or the tenant no longer allows this client.");
            return;
        }

        var allowed = groups.AllowedFor(properties, await applications.GetPermissionsAsync(application!, ct));
        principal.SetScopes(principal.GetScopes().Where(
            scope => scope is Scopes.OfflineAccess or Scopes.OpenId
                || allowed.Contains(scope)));
        var kind = ApplicationKinds.In(properties);
        principal.SetClaim(ApplicationKinds.ChannelClaimType, ApplicationKinds.ChannelOf(kind));
        foreach (var claim in principal.FindAll(ApplicationKinds.ChannelClaimType))
            claim.SetDestinations(Destinations.AccessToken);

        var settings = await applications.GetSettingsAsync(application!, ct);
        principal.SetAccessTokenLifetime(
            Shortest(maximum.AccessToken, remaining, LifetimeIn(settings, ClientSettings.AccessToken)));
        principal.SetRefreshTokenLifetime(
            Shortest(
                remaining,
                maximum.UnusedRefreshToken,
                LifetimeIn(settings, ClientSettings.RefreshToken)));
    }

    private static TimeSpan? Shortest(params TimeSpan?[] lifetimes) => lifetimes.Min();

    private static TimeSpan? LifetimeIn(ImmutableDictionary<string, string> settings, string name) =>
        settings.TryGetValue(name, out var text)
        && TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var lifetime)
            ? lifetime
            : null;
}
