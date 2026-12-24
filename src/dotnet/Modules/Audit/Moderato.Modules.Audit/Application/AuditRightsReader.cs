using System.Security.Claims;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Authorization;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Audit.Application;

// Per request: the authorization asks first, then the use case.
internal sealed class AuditRightsReader(
    AuditedModules modules,
    IOptions<PermissionOptions> permissions,
    IUnitAccess access,
    IUnitTree? units
)
{
    private AuditRights? _rights;

    public async ValueTask<AuditRights> GetAsync(ClaimsPrincipal user, CancellationToken cancellationToken) =>
        _rights ??= new AuditRights(units is null
            ? [.. AuditRights.All(modules.Names)
                .Where(right => user.HasPermission(right.Permission, permissions.Value.ClaimType))]
            : await GetPerUnitAsync(cancellationToken).ConfigureAwait(false));

    private async Task<IReadOnlyList<AuditRight>> GetPerUnitAsync(CancellationToken cancellationToken)
    {
        var granted = new List<AuditRight>();
        foreach (var right in AuditRights.All(modules.Names))
        {
            var visible = await access.GetAsync(right.Permission, cancellationToken).ConfigureAwait(false);
            if (!visible.IsNone)
                granted.Add(right with { Units = visible.IsEverywhere ? null : UnitsOf(visible) });
        }

        return granted;
    }

    // A record stores only its own unit: a role on a higher unit becomes every unit below it.
    private static HashSet<Guid> UnitsOf(VisibleUnits visible) =>
    [
        .. visible.ThisLevelOnly.Select(unit => unit.Value),
        .. visible.WithBelow.Select(unit => unit.Value),
        .. visible.WithBelow.SelectMany(visible.Tree.Below).Select(unit => unit.Id.Value),
    ];
}
