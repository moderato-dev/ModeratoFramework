using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Units;

/// <summary>The units the credential of this request is limited to, set by an authentication handler. The request must
/// name one of them or a unit below one; otherwise it is refused with <see cref="UnitProblemCodes.UnitNotAllowed"/>.
/// Without this feature the credential is not limited.</summary>
/// <param name="units">The units; at least one.</param>
public sealed class CredentialUnitsFeature(
    IReadOnlyList<UnitId> units
)
{
    /// <summary>The units the credential works in, with everything below them.</summary>
    public IReadOnlyList<UnitId> Units { get; } = units;
}
