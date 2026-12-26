using Moderato.Results;
using Moderato.Units.Primitives;

namespace Moderato.Units.Abstractions;

/// <summary>No unit has this ID in the tenant (or app).</summary>
/// <param name="UnitId">The ID.</param>
public sealed record UnitNotFoundError(UnitId UnitId) : NotFoundError("units.not-found");

/// <summary>The unit, or a unit above it, is archived: read-only.</summary>
/// <param name="UnitId">The archived unit.</param>
public sealed record UnitArchivedError(UnitId UnitId) : StateConflictError(UnitArchivedException.Code);

/// <summary>Another unit below the same parent uses the slug, or still holds it after a rename.</summary>
/// <param name="Slug">The slug.</param>
public sealed record UnitSlugTakenError(UnitSlug Slug) : StateConflictError("units.slug-taken");

/// <summary>The name is empty or longer than 128 characters.</summary>
public sealed record InvalidUnitNameError() : InvalidError("units.name-invalid");

/// <summary>Why <see cref="IUnits.CreateAsync"/> created nothing.</summary>
public union CreateUnitError(
    InvalidUnitNameError,
    UnitNotFoundError,
    UnitArchivedError,
    UnitSlugTakenError);

/// <summary>Why <see cref="IUnits.RenameAsync"/> changed nothing.</summary>
public union RenameUnitError(
    InvalidUnitNameError,
    UnitNotFoundError,
    UnitArchivedError,
    UnitSlugTakenError,
    ConcurrencyConflictError);

/// <summary>Why a unit was not archived or restored.</summary>
public union ChangeUnitStatusError(
    UnitNotFoundError,
    UnitArchivedError,
    ConcurrencyConflictError);
