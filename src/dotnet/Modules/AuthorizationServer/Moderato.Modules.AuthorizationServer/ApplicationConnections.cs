using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ApplicationConnections(
    AuthorizationServerDbContext database,
    IOpenIddictApplicationManager applications,
    IOpenIddictAuthorizationManager authorizations,
    IOpenIddictTokenManager tokens,
    Consents consents,
    PermissionGroups groups,
    McpClientAccess access,
    IServiceProvider services
) : IApplicationConnections
{
    public async Task<IReadOnlyList<ApplicationConnection>> ListAsync(ConnectionScope scope, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        var found = new List<ApplicationConnection>();
        var known = new Dictionary<Guid, Described>();
        foreach (var row in await RowsAsync(scope, ct))
        {
            if (row.Application is not { } application)
                continue;

            if (!known.TryGetValue(application.Id, out var described))
                known[application.Id] = described = await DescribeAsync(application.Id, ct);
            var scopes = row.Scopes is null ? [] : JsonSerializer.Deserialize<string[]>(row.Scopes)!;
            found.Add(new ApplicationConnection(
                row.Id,
                row.Subject!,
                described.ClientId,
                described.DisplayName,
                described.Kind,
                described.IsVerified,
                [.. scopes.Where(groups.Names.Contains)],
                ConnectionTenants.Of(row),
                UtcOf(row.CreationDate!.Value)));
        }

        return [.. found.OrderByDescending(connection => connection.ConnectedAt)];
    }

    public async Task<bool> EndAsync(ConnectionScope scope, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        var row = (await RowsAsync(scope, ct, id)).FirstOrDefault();
        return row is not null && await EndAsync(row, ct);
    }

    public async Task<int> EndAllAsync(ConnectionScope scope, string? clientId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        var ended = 0;
        foreach (var row in await RowsAsync(scope, ct))
        {
            if (clientId is not null
                && (row.Application is null || (await DescribeAsync(row.Application.Id, ct)).ClientId != clientId))
                continue;

            if (await EndAsync(row, ct))
                ended++;
        }

        return ended;
    }

    // OpenIddict stores UTC, but the database gives it back without a kind: read as local time otherwise.
    private static DateTimeOffset UtcOf(DateTime stored) => new(DateTime.SpecifyKind(stored, DateTimeKind.Utc));

    // Connections have the tenant on their authorization; those from before it was kept, and the consents that
    // only remember an answer, are none.
    private async Task<List<OpenIddictEntityFrameworkCoreAuthorization<Guid>>> RowsAsync(
        ConnectionScope scope,
        CancellationToken ct,
        Guid? id = null)
    {
        var query = database.Set<OpenIddictEntityFrameworkCoreAuthorization<Guid>>()
            .Include(row => row.Application)
            .Where(row => row.Status == Statuses.Valid && row.Type == AuthorizationTypes.AdHoc);
        if (id is { } one)
            query = query.Where(row => row.Id == one);
        if (scope.User is { } user)
        {
            var subject = user.ToString();
            query = query.Where(row => row.Subject == subject);
        }

        if (scope.Tenant is not { } tenant)
            return await query.ToListAsync(ct);

        // The stored text narrows the query; the property decides.
        var tenantId = tenant.ToString();
        var rows = await query.Where(row => row.Properties!.Contains(tenantId)).ToListAsync(ct);
        return [.. rows.Where(row => ConnectionTenants.Of(row) == tenantId)];
    }

    private async Task<bool> EndAsync(OpenIddictEntityFrameworkCoreAuthorization<Guid> row, CancellationToken ct)
    {
        var id = row.Id.ToString();
        await tokens.RevokeByAuthorizationIdAsync(id, ct);
        if (!await authorizations.TryRevokeAsync(row, ct))
            return false;

        if (row.Application is { } application)
        {
            await consents.ForgetAsync(row.Subject!, application, ConnectionTenants.Of(row), ct);
            await ConsentEvents.WithdrawnAsync(
                services,
                row.Subject!,
                (await DescribeAsync(application.Id, ct)).ClientId,
                ct,
                ConnectionTenants.Of(row));
        }

        return true;
    }

    private async Task<Described> DescribeAsync(Guid id, CancellationToken ct)
    {
        var stored = (await applications.FindByIdAsync(id.ToString(), ct))!;
        var descriptor = new OpenIddictApplicationDescriptor();
        await applications.PopulateAsync(descriptor, stored, ct);
        var source = SelfRegistration.In(descriptor.Properties)?.Source ?? ClientSource.App;
        return new Described(
            descriptor.ClientId!,
            descriptor.DisplayName,
            ApplicationKinds.In(descriptor.Properties),
            access.IsVerified(new McpClient(descriptor.ClientId!, source)));
    }

    private sealed record Described(
        string ClientId,
        string? DisplayName,
        ApplicationKind Kind,
        bool IsVerified
    );
}
