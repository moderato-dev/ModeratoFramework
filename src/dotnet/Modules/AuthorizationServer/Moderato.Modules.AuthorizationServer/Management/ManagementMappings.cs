using Moderato.Contracts;
using Moderato.Units.Primitives;

namespace Moderato.Modules.AuthorizationServer.Management;

internal static class ManagementMappings
{
    public static ApplicationItem ToItem(this ApplicationRegistration application, int connections) => new()
    {
        ClientId = application.ClientId,
        DisplayName = application.DisplayName,
        Kind = application.Kind,
        IsVerified = application.IsVerified,
        Connections = connections,
    };

    public static ApplicationItem ToApplicationItem(this ApplicationConnection connection, int connections) => new()
    {
        ClientId = connection.ClientId,
        DisplayName = connection.DisplayName,
        Kind = connection.Kind,
        IsVerified = connection.IsVerified,
        Connections = connections,
    };

    public static ConnectionItem ToItem(
        this ApplicationConnection connection,
        IReadOnlyDictionary<Owner, string> users,
        IReadOnlyDictionary<string, string> tenants) => new()
        {
            ConnectionId = connection.Id,
            UserId = connection.UserId,
            UserName = users.GetValueOrDefault(connection.Owner()),
            ClientId = connection.ClientId,
            DisplayName = connection.DisplayName,
            IsVerified = connection.IsVerified,
            PermissionGroups = connection.PermissionGroups,
            TenantName = connection.TenantId is { } tenant ? tenants.GetValueOrDefault(tenant, tenant) : null,
            ConnectedAt = connection.ConnectedAt,
        };

    public static PersonalKeyItem ToItem(
        this PersonalKeyInfo key,
        IReadOnlyDictionary<Owner, string> users,
        IReadOnlyDictionary<string, string> tenants,
        IReadOnlyDictionary<UnitId, string> units) => new()
        {
            PersonalKeyId = key.Id,
            UserId = key.UserId,
            UserName = users.GetValueOrDefault(key.Owner()),
            Name = key.Name,
            Prefix = key.Prefix,
            PermissionGroups = key.PermissionGroups,
            TenantNames = [.. key.Tenants.Select(id => tenants.GetValueOrDefault(id.ToString(), id.ToString()))],
            UnitNames = [.. key.Units.Select(id => units.GetValueOrDefault(id, id.Value.ToString("D")))],
            ExpiresAt = key.ExpiresAt,
            LastUsedAt = key.LastUsedAt,
        };

    // An admin of a tenant never learns in which other tenants a key works, nor which units: a unit of a key of
    // several tenants may belong to another tenant.
    public static PersonalKeyInfo SeenIn(this PersonalKeyInfo key, PersonalKeyScope scope) =>
        scope.Tenant is { } tenant
            ? key with
            {
                Tenants = [tenant],
                Units = key.Tenants.All(of => of == tenant) ? key.Units : [],
            }
            : key;

    public static Owner Owner(this ApplicationConnection connection) => new(connection.UserId, connection.TenantId);

    public static Owner Owner(this PersonalKeyInfo key) =>
        new(key.UserId, key.Tenants.Count == 0 ? null : key.Tenants[0].ToString());

    public static PagedResult<T> PageOf<T>(IReadOnlyCollection<T> all, PageRequest page) => PagedResult.Create<T>(
        [.. all.Skip((page.Page - 1) * page.PageSize).Take(page.PageSize)],
        page,
        all.Count);

    public static async Task<PagedResult<TItem>> MapAsync<T, TItem>(
        this PagedResult<T> page,
        Func<IReadOnlyList<T>, Task<IReadOnlyList<TItem>>> map) =>
        PagedResult.Create(await map(page.Items), page.Page, page.PageSize, page.TotalItems);
}
