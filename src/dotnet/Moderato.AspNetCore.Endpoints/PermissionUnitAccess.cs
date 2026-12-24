using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Units.Abstractions;

namespace Moderato.AspNetCore.Endpoints;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class PermissionUnitAccess(
    IServiceProvider services,
    IOptions<PermissionOptions> permissions
) : IUnitAccess
{
    // Resolved here, not in the constructor: a host without lists over units needs no unit tree.
    public async ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken)
    {
        var tree = services.GetService<IUnitTree>() ?? throw new InvalidOperationException(
            "The app does not say where its units are stored: add services.AddUnitTree<TDbContext>() next to the "
            + "DbContext that maps them.");
        var units = await tree.GetAsync(cancellationToken).ConfigureAwait(false);
        var user = services.GetRequiredService<ICurrentUser>().Principal;
        return user.HasPermission(permission, permissions.Value.ClaimType)
            ? VisibleUnits.Everywhere(units)
            : VisibleUnits.Of(units, []);
    }
}
