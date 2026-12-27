using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Application;

internal sealed class ReadUnitMembers(
    RoleCatalog catalog,
    IUnitMemberReadStore store,
    IServiceProvider services
)
{
    public async Task<Result<PagedResult<UnitMemberItem>, UnitNotFoundError>> ListAsync(
        Guid unitId,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        // Not in the constructor: an app without units has no tree, and no endpoint for this.
        var units = await services.GetRequiredService<IUnitTree>().GetAsync(cancellationToken);
        var path = units.WithAbove(UnitId.From(unitId));
        if (path.Count == 0)
            return new UnitNotFoundError(UnitId.From(unitId));

        return await store.ListAsync(
            unitId,
            [.. path.Skip(1).Select(unit => unit.Id.Value)],
            await catalog.GetAllAsync(cancellationToken),
            page,
            cancellationToken);
    }
}

internal interface IUnitMemberReadStore
{
    Task<PagedResult<UnitMemberItem>> ListAsync(
        Guid unitId,
        IReadOnlyList<Guid> above,
        IReadOnlyList<RoleEntry> roles,
        PageRequest page,
        CancellationToken cancellationToken);
}
