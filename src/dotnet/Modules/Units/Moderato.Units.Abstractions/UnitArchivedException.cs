using Moderato.Units.Primitives;

namespace Moderato.Units.Abstractions;

/// <summary>A write in an archived unit, refused when it is saved: in a request (409), a job or a message
/// handler.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Always names the unit.")]
public sealed class UnitArchivedException : InvalidOperationException
{
    /// <summary>The <c>code</c> of the Problem Details.</summary>
    public const string Code = "units.archived";

    /// <summary>Creates the exception.</summary>
    /// <param name="unitId">The unit of the write.</param>
    public UnitArchivedException(UnitId unitId)
        : base($"Unit '{unitId}' is archived, itself or with a unit above it: it is read-only. Restore it to change "
            + "its data.") => UnitId = unitId;

    /// <summary>The unit of the write.</summary>
    public UnitId UnitId { get; }
}
