using System.Diagnostics.CodeAnalysis;
using Moderato.Contracts;

namespace Moderato.Modules.AuthorizationServer.Management;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ManagePersonalKeys(
    IPersonalKeys keys,
    AdminScopes scopes,
    OwnerNames names,
    TimeProvider time
)
{
    public async Task<PagedResult<PersonalKeyItem>> ListAsync(
        ManagedReach reach,
        PageRequest page,
        CancellationToken ct)
    {
        var working = new PersonalKeyFilter { ExpiresAfter = time.GetUtcNow() };
        var scope = scopes.PersonalKeysOf(reach);
        var found = (await keys.FindAsync(scope, working, ct)).Select(key => key.SeenIn(scope)).ToList();
        return await ManagementMappings.PageOf(found, page).MapAsync<PersonalKeyInfo, PersonalKeyItem>(
            async shown =>
            {
                var users = await names.UsersAsync(shown.Select(key => key.Owner()), ct);
                var tenants = await names.TenantsAsync(
                    shown.SelectMany(key => key.Tenants).Select(tenant => tenant.ToString()),
                    ct);
                return [.. shown.Select(key => key.ToItem(users, tenants))];
            });
    }

    // One that was revoked already, or that the caller cannot see, is no error.
    public Task RevokeAsync(ManagedReach reach, Guid personalKeyId, CancellationToken ct) =>
        keys.RevokeSelectedAsync(scopes.PersonalKeysOf(reach), [personalKeyId], ct);
}
