using Microsoft.Extensions.Options;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Units;

/// <summary>Links into a unit from outside a request of that unit (a mail, a job, a list over units). Store the ID, make
/// the link when it is shown: it then has the current slugs. Scoped.</summary>
/// <param name="options">The path formats.</param>
/// <param name="units">The units of the tenant (or app).</param>
public sealed class UnitLinks(
    IOptions<UnitResolutionOptions> options,
    IUnitTree units
)
{
    /// <summary><c>/items</c> → <c>/w/core/p/studio/items</c>, in the app's path format, without the tenant
    /// (<c>TenantLinks</c>). Unchanged for a unit that does not exist and without a path for its type.</summary>
    /// <param name="unit">The unit.</param>
    /// <param name="localPath">A path of the app, with or without a query.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async ValueTask<string> PathOfAsync(
        UnitId unit,
        string localPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(localPath);
        var path = (await units.GetAsync(cancellationToken)).WithAbove(unit);
        return path.Count > 0 && options.Value.Formats.FirstOrDefault(format => format.IsFor(path[0].UnitType)) is
            { } known
            ? known.For(path.Reverse().Select(level => level.Slug)) + localPath
            : localPath;
    }
}
