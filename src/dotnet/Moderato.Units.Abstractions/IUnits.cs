using Moderato.Results;
using Moderato.Units.Primitives;

namespace Moderato.Units.Abstractions;

/// <summary>Creates, renames, archives and restores the units of the current tenant (or app). It saves at once and
/// checks no permission: the use case of the app does (<see cref="IUnitAccess"/>). Registered with
/// <c>AddUnitTree&lt;TDbContext&gt;()</c>.</summary>
public interface IUnits
{
    /// <summary>Stores a new unit, below its parent when its type has one.</summary>
    /// <param name="unit">The unit: a new ID, a slug and a name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<Result<CreateUnitError>> CreateAsync(Unit unit, CancellationToken cancellationToken);

    /// <summary>Changes the slug, the name or both. What happens to the old slug is the choice of the app in
    /// <c>AddUnitTree</c>.</summary>
    /// <param name="id">The unit.</param>
    /// <param name="slug">The new slug, or the current one.</param>
    /// <param name="name">The new name, or the current one.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<Result<RenameUnitError>> RenameAsync(
        UnitId id,
        UnitSlug slug,
        string name,
        CancellationToken cancellationToken);

    /// <summary>Makes the unit and every unit below it read-only and hidden. Archiving it again changes
    /// nothing.</summary>
    /// <param name="id">The unit.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<Result<ChangeUnitStatusError>> ArchiveAsync(UnitId id, CancellationToken cancellationToken);

    /// <summary>Brings the unit back with everything that was archived with it; a unit below it that was archived on
    /// its own stays archived. Refused while a unit above it is archived.</summary>
    /// <param name="id">The unit.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<Result<ChangeUnitStatusError>> RestoreAsync(UnitId id, CancellationToken cancellationToken);
}
