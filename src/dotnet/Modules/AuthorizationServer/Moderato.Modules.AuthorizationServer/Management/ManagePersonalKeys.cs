using Moderato.Auditing.Abstractions;
using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Moderato.AspNetCore.Identity;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units.Primitives;

namespace Moderato.Modules.AuthorizationServer.Management;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ManagePersonalKeys(
    IPersonalKeys keys,
    AdminScopes scopes,
    OwnerNames names,
    TimeProvider time,
    UnitsOfKeys units,
    PersonalKeyLimitPolicy limits,
    ConnectedUsers connected,
    ICurrentUser currentUser,
    IAuditScopeFactory audits
)
{
    private const string UnitsRefused = "A key can only be limited to units of this organization that you may see.";

    public async Task<PagedResult<PersonalKeyItem>> ListAsync(
        ManagedReach reach,
        PageRequest page,
        Guid? unit,
        CancellationToken ct)
    {
        var working = new PersonalKeyFilter
        {
            ExpiresAfter = time.GetUtcNow(),
            Unit = unit is { } id ? UnitId.From(id) : null,
        };
        var scope = scopes.PersonalKeysOf(reach);
        var found = (await keys.FindAsync(scope, working, ct)).Select(key => key.SeenIn(scope)).ToList();
        return await ManagementMappings.PageOf(found, page).MapAsync<PersonalKeyInfo, PersonalKeyItem>(
            async shown =>
            {
                var users = await names.UsersAsync(shown.Select(key => key.Owner()), ct);
                var tenants = await names.TenantsAsync(
                    shown.SelectMany(key => key.Tenants).Select(tenant => tenant.ToString()),
                    ct);
                var unitNames = await units.NamesAsync(shown, ct);
                return [.. shown.Select(key => key.ToItem(users, tenants, unitNames))];
            });
    }

    public async Task<PersonalKeyOptionsResponse> OptionsAsync(ClaimsPrincipal session, CancellationToken ct)
    {
        var limit = limits.For(TenantsOf(session));
        return new PersonalKeyOptionsResponse
        {
            PermissionGroups = limit.IsAllowed ? [.. limit.Groups.Order(StringComparer.Ordinal)] : [],
            MaximumLifetimeDays = (int)limit.Longest.TotalDays,
            Units = await OfferedUnitsAsync(session, ct),
        };
    }

    // The sign-in scheme and the tenant are those of the session the key is made from.
    public async Task<CreatedPersonalKeyResponse> CreateAsync(
        ClaimsPrincipal session,
        CreatePersonalKeyRequest request,
        CancellationToken ct)
    {
        using var audit = audits.Begin("audit.authorization-server.personal-key-created");

        var unitIds = request.UnitIds ?? [];
        await CheckUnitsAsync(session, unitIds, ct);
        return ResponseOf(await keys.CreateAsync(
            User,
            SchemeOf(session),
            new NewPersonalKey(request.Name, request.ExpiresAt, request.PermissionGroups)
            {
                Tenants = TenantIdsOf(session),
                Units = [.. unitIds.Select(UnitId.From)],
            },
            ct));
    }

    // Null: the user has no such working key.
    public async Task<CreatedPersonalKeyResponse?> DuplicateAsync(
        ClaimsPrincipal session,
        Guid personalKeyId,
        DuplicatePersonalKeyRequest request,
        CancellationToken ct)
    {
        using var audit = audits.Begin("audit.authorization-server.personal-key-duplicated");

        var own = await keys.ListAsync(User, ct);
        if (own.FirstOrDefault(key => key.Id == personalKeyId && key.RevokedAt is null) is not { } source)
            return null;

        await CheckUnitsAsync(session, [.. source.Units.Select(unit => unit.Value)], ct);
        return await keys.DuplicateAsync(User, personalKeyId, request.ExpiresAt, ct) is { } copy
            ? ResponseOf(copy)
            : null;
    }

    // The same units as the options offer; one message, so it never tells that a unit exists elsewhere.
    private async Task CheckUnitsAsync(ClaimsPrincipal session, IReadOnlyList<Guid> unitIds, CancellationToken ct)
    {
        if (unitIds.Count == 0)
            return;

        var offered = (await OfferedUnitsAsync(session, ct)).Select(unit => unit.UnitId).ToHashSet();
        if (!unitIds.All(offered.Contains))
            throw new RefusedPersonalKeyException(UnitsRefused, nameof(unitIds));
    }

    private Task<PersonalKeyUnitOption[]> OfferedUnitsAsync(ClaimsPrincipal session, CancellationToken ct) =>
        units.VisibleAsync(TenantIdsOf(session) is [var tenant, ..] ? tenant : null, ct);

    private AppUserId User => AppUserId.Parse(currentUser.UserId!, null);

    private static string SchemeOf(ClaimsPrincipal session) =>
        session.FindFirst(ConnectedUsers.SchemeClaimType)?.Value
        ?? throw new InvalidOperationException("The session has no sign-in scheme.");

    private string[] TenantsOf(ClaimsPrincipal session) =>
        session.FindFirst(connected.TenantClaimType)?.Value is { Length: > 0 } tenant ? [tenant] : [];

    private IReadOnlyList<TenantId> TenantIdsOf(ClaimsPrincipal session) =>
        [.. TenantsOf(session).Select(tenant => TenantId.Parse(tenant, null))];

    private static CreatedPersonalKeyResponse ResponseOf(CreatedPersonalKey created) => new()
    {
        PersonalKeyId = created.Key.Id,
        Name = created.Key.Name,
        Secret = created.Secret,
        ExpiresAt = created.Key.ExpiresAt,
    };

    // One that was revoked already, or that the caller cannot see, is no error.
    public async Task RevokeAsync(ManagedReach reach, Guid personalKeyId, CancellationToken ct)
    {
        using var audit = audits.Begin("audit.authorization-server.personal-key-revoked");

        await keys.RevokeSelectedAsync(scopes.PersonalKeysOf(reach), [personalKeyId], ct);
    }
}
