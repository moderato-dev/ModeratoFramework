using System.Diagnostics.CodeAnalysis;
using Moderato.Units.Primitives;

namespace Moderato.Units.Abstractions;

/// <summary>The visible units below the scope's <typeparamref name="THigher"/>, for a list over one higher unit:
/// <c>visible.Below&lt;Region&gt;()</c>.</summary>
/// <typeparam name="THigher">The unit type of the higher unit.</typeparam>
[SuppressMessage(
    "Major Code Smell",
    "S2326:Unused type parameters should be removed",
    Justification = "Names the higher unit type of the list.")]
public sealed class VisibleUnitsBelow<THigher>
    where THigher : Unit
{
    internal VisibleUnitsBelow(VisibleUnits visible) => Visible = visible;

    /// <summary>Where the user has the permission.</summary>
    public VisibleUnits Visible { get; }
}
