using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Identity;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>The clients that are connected to the app as a user.</summary>
public interface IUserConnections
{
    /// <summary>Ends every connection of a user, access and refresh tokens. Blocking a user in the identity module does
    /// it; an app with an own user store calls it. A blocked user is refused anyway, this keeps the old connections
    /// closed when the user is unblocked later.</summary>
    Task EndAllAsync(AppUserId user, CancellationToken ct);

    /// <summary>Takes the access of one application away, in every tenant: ends its connections as this user and
    /// forgets the remembered consent, so it must ask again. Recorded as a security event.</summary>
    /// <returns><see langword="false"/> when the application had no access.</returns>
    Task<bool> EndAsync(AppUserId user, string clientId, CancellationToken ct);
}

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class UserConnections(
    IOpenIddictApplicationManager applications,
    IOpenIddictAuthorizationManager authorizations,
    IOpenIddictTokenManager tokens,
    Consents consents,
    IApplicationConnections connections,
    IOptionsMonitor<ConnectionSettings> settings,
    IServiceProvider services
) : IUserConnections,
    IUserAccessEnder
{
    public async Task EndAllAsync(AppUserId user, CancellationToken ct)
    {
        await authorizations.RevokeBySubjectAsync(user.ToString(), ct);
        await tokens.RevokeBySubjectAsync(user.ToString(), ct);
    }

    Task IUserAccessEnder.EndAsync(AppUserId user, CancellationToken ct) => EndAllAsync(user, ct);

    async Task IUserAccessEnder.EndAfterPasswordChangeAsync(AppUserId user, CancellationToken ct)
    {
        var scope = ConnectionScope.OfUser(user);
        foreach (var connection in await connections.ListAsync(scope, ct))
        {
            if (EndsOnPasswordChange(connection.TenantId))
                await connections.EndAsync(scope, connection.Id, ct);
        }
    }

    public async Task<bool> EndAsync(AppUserId user, string clientId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        if (await applications.FindByClientIdAsync(clientId, ct) is not { } application)
            return false;

        var id = await applications.GetIdAsync(application, ct);
        var subject = user.ToString();
        await consents.ForgetLastChoicesAsync(subject, application, ct);
        var ended = await authorizations.RevokeAsync(subject, id, Statuses.Valid, type: null, ct)
            + await tokens.RevokeAsync(subject, id, Statuses.Valid, type: null, ct);
        if (ended == 0)
            return false;

        await ConsentEvents.WithdrawnAsync(services, subject, clientId, ct);
        return true;
    }

    // A tenant can only be stricter.
    private bool EndsOnPasswordChange(string? tenantId) =>
        settings.CurrentValue.IsEndedByPasswordChange
        || (tenantId is not null && settings.Get(tenantId).IsEndedByPasswordChange);
}
