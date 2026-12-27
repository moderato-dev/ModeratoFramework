using Moderato.Auditing.Abstractions;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Moderato.AspNetCore.Identity;
using Moderato.Contracts;

namespace Moderato.Modules.AuthorizationServer.Management;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ManageConnections(
    IApplicationConnections connections,
    IApplications applications,
    AdminScopes scopes,
    OwnerNames names,
    IAuditScopeFactory audits
)
{
    // A tenant sees the applications its users connected; what is registered is of the platform.
    public async Task<PagedResult<ApplicationItem>> ApplicationsAsync(
        ManagedReach reach,
        PageRequest page,
        CancellationToken ct)
    {
        var connected = (await connections.ListAsync(scopes.ConnectionsOf(reach), ct))
            .GroupBy(connection => connection.ClientId, StringComparer.Ordinal)
            .ToDictionary(ofClient => ofClient.Key, ofClient => ofClient.ToList(), StringComparer.Ordinal);
        var items = reach == ManagedReach.Platform
            ? (await applications.ListAsync(ct)).Select(
                application => application.ToItem(connected.GetValueOrDefault(application.ClientId)?.Count ?? 0))
            : connected.Values.Select(ofClient => ofClient[0].ToApplicationItem(ofClient.Count));
        ApplicationItem[] sorted =
        [
            .. items
                .OrderBy(item => item.DisplayName ?? item.ClientId, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(item => item.ClientId, StringComparer.Ordinal),
        ];
        return ManagementMappings.PageOf(sorted, page);
    }

    public async Task<PagedResult<ConnectionItem>> ListAsync(
        ManagedReach reach,
        string? clientId,
        PageRequest page,
        CancellationToken ct)
    {
        var found = await connections.ListAsync(scopes.ConnectionsOf(reach), ct);
        if (clientId is not null)
            found = [.. found.Where(connection => connection.ClientId == clientId)];

        return await ManagementMappings.PageOf(found, page).MapAsync<ApplicationConnection, ConnectionItem>(
            async shown =>
            {
                var users = await names.UsersAsync(shown.Select(connection => connection.Owner()), ct);
                var tenants = await names.TenantsAsync(shown.Select(connection => connection.TenantId), ct);
                return [.. shown.Select(connection => connection.ToItem(users, tenants))];
            });
    }

    // One that has ended already, or that the caller cannot see, is no error.
    public async Task EndAsync(ManagedReach reach, Guid connectionId, CancellationToken ct)
    {
        using var audit = audits.Begin("audit.authorization-server.connection-ended");

        await connections.EndAsync(scopes.ConnectionsOf(reach), connectionId, ct);
    }

    public async Task<EndedConnectionsResponse> EndAllAsync(
        ManagedReach reach,
        EndConnectionsRequest request,
        CancellationToken ct)
    {
        using var audit = audits.Begin("audit.authorization-server.connections-ended");

        var scope = scopes.ConnectionsOf(reach);
        if (request.UserId is { } userId)
        {
            if (!AppUserId.TryParse(userId, CultureInfo.InvariantCulture, out var user))
                return new EndedConnectionsResponse { Ended = 0 };

            scope = scope with { User = user };
        }

        return new EndedConnectionsResponse { Ended = await connections.EndAllAsync(scope, request.ClientId, ct) };
    }
}
