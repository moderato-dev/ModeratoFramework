using System.Diagnostics.CodeAnalysis;

namespace Moderato.StronglyTypedValues;

/// <summary>
/// How a <see cref="Guid"/> ID makes new values. A <see cref="Guid"/> ID states it in
/// <see cref="StronglyTypedIdAttribute(GuidKind)"/> (there is no default); the generator adds the matching <c>New</c>.
/// Copied as <c>IdGuidKind</c> in Moderato.StronglyTypedValues.Generators (same names and values): change both.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1008:Enums should have zero value",
    Justification = "No default kind on purpose: a Guid ID states one (ADR-0023); 0 is reported by MODID006.")]
public enum GuidKind
{
    /// <summary>Random (RFC 9562 version 4): reveals nothing about when it was made. <c>New()</c>.</summary>
    V4 = 1,

    /// <summary>
    /// Time-ordered (RFC 9562 version 7): sorts by creation time everywhere except SQL Server.
    /// <c>New(TimeProvider)</c>.
    /// </summary>
    V7 = 2,

    /// <summary>
    /// Time-ordered in SQL Server's <c>uniqueidentifier</c> order (<see cref="SqlServerSequentialGuid"/>): for a
    /// clustered key on SQL Server. <c>New(TimeProvider)</c>.
    /// </summary>
    SqlServerSequential = 3,
}
