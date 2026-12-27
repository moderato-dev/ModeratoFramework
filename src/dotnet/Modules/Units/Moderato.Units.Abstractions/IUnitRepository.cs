using Moderato.Results;
using Moderato.Units.Primitives;

namespace Moderato.Units.Abstractions;

/// <summary>Loads and saves the units of one type in the current tenant (or app). It decides nothing and checks no
/// permission: the unit and the use case do (<see cref="IUnitAccess"/>). Registered with
/// <c>AddUnitTree&lt;TDbContext&gt;()</c>.</summary>
/// <typeparam name="TUnit">The unit type.</typeparam>
public interface IUnitRepository<TUnit>
    where TUnit : Unit
{
    /// <summary>The unit, archived or not; <see langword="null"/> when it does not exist here.</summary>
    /// <param name="id">The unit.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<TUnit?> GetAsync(UnitId id, CancellationToken cancellationToken);

    /// <summary>Whether a unit of this highest type uses the slug, or still holds it after a rename.</summary>
    /// <param name="slug">The slug of a new unit.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="InvalidOperationException">The type is below another one: use
    /// <see cref="SlugExistsBelowAsync"/>.</exception>
    Task<bool> SlugExistsAsync(UnitSlug slug, CancellationToken cancellationToken);

    /// <summary>Whether a unit below this parent uses the slug, or still holds it after a rename.</summary>
    /// <param name="parentId">The parent of a new unit.</param>
    /// <param name="slug">The slug of a new unit.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<bool> SlugExistsBelowAsync(UnitId parentId, UnitSlug slug, CancellationToken cancellationToken);

    /// <summary>Whether another unit below the same parent uses the slug, or still holds it: before a
    /// rename.</summary>
    /// <param name="unit">The unit to rename; its own current and old slugs do not count.</param>
    /// <param name="slug">The new slug.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<bool> SlugExistsBesideAsync(TUnit unit, UnitSlug slug, CancellationToken cancellationToken);

    /// <summary>Stores a new unit. The error: another request took the slug at the same moment.</summary>
    /// <param name="unit">The new unit.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<Result<UnitSlugTakenError>> AddAsync(TUnit unit, CancellationToken cancellationToken);

    /// <summary>Saves a unit of <see cref="GetAsync"/>; <c>AddUnitTree</c> chooses what an old slug does. The errors:
    /// another request took the slug or changed the unit at the same moment.</summary>
    /// <param name="unit">The changed unit.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<Result<SaveUnitError>> SaveAsync(TUnit unit, CancellationToken cancellationToken);
}
