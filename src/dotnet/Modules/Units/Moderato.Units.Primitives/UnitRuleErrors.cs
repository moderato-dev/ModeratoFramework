using Moderato.Results;

namespace Moderato.Units.Primitives;

/// <summary>The name is empty or longer than <see cref="Unit.NameMaxLength"/> characters.</summary>
public sealed record InvalidUnitNameError() : InvalidError("units.name-invalid");

/// <summary>The unit, or a unit above it, is archived: read-only.</summary>
/// <param name="UnitId">The archived unit.</param>
public sealed record UnitArchivedError(UnitId UnitId) : StateConflictError("units.archived");

/// <summary>Why <see cref="Unit.Rename"/> changed nothing.</summary>
public union RenameUnitRuleError(InvalidUnitNameError, UnitArchivedError);
