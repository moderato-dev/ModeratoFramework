using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Units.Abstractions;

namespace Moderato.Units;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class ClaimsUnitAccess(
    IServiceProvider services
) : IUnitAccess
{
    // ModeratoClaimTypes.Permission; a level 1 package does not reference Moderato.Authorization (ADR-0042).
    private const string PermissionClaimType = "permission";

    // Resolved here, not in the constructor: a host without lists over units needs no unit tree.
    public async ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken)
    {
        var tree = services.GetService<IUnitTree>() ?? throw new InvalidOperationException(
            "The app does not say where its units are stored: add services.AddUnitTree<TDbContext>() next to the "
            + "DbContext that maps them.");
        var units = await tree.GetAsync(cancellationToken).ConfigureAwait(false);
        return services.GetRequiredService<ICurrentUser>().Principal.HasClaim(PermissionClaimType, permission)
            ? VisibleUnits.Everywhere(units)
            : VisibleUnits.Of(units, []);
    }
}
