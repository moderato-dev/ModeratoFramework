using Moderato.Results;
using Moderato.Units.Primitives;

namespace Moderato.Units.Abstractions;

/// <summary>No unit has this ID in the tenant (or app).</summary>
/// <param name="UnitId">The ID.</param>
public sealed record UnitNotFoundError(UnitId UnitId) : NotFoundError("units.not-found");

/// <summary>Another unit below the same parent uses the slug, or still holds it after a rename.</summary>
/// <param name="Slug">The slug.</param>
public sealed record UnitSlugTakenError(UnitSlug Slug) : StateConflictError("units.slug-taken");

/// <summary>Why <c>IUnitRepository&lt;TUnit&gt;.SaveAsync</c> saved nothing.</summary>
public union SaveUnitError(UnitSlugTakenError, ConcurrencyConflictError);

/// <summary>Why a use case created no unit.</summary>
public union CreateUnitError(
    InvalidUnitNameError,
    UnitNotFoundError,
    UnitArchivedError,
    UnitSlugTakenError);

/// <summary>Why a use case renamed no unit.</summary>
public union RenameUnitError(
    InvalidUnitNameError,
    UnitNotFoundError,
    UnitArchivedError,
    UnitSlugTakenError,
    ConcurrencyConflictError);

/// <summary>Why a use case archived or restored no unit.</summary>
public union ChangeUnitStatusError(
    UnitNotFoundError,
    UnitArchivedError,
    UnitSlugTakenError,
    ConcurrencyConflictError);
