using Moderato.Units.Primitives;

namespace Banking.Application.Contracts.Branches;

// <snippet:unit-types>
/// <summary>A region of the bank: the highest unit.</summary>
public sealed class Region : Unit;

/// <summary>A branch, below a region.</summary>
public sealed class Branch : Unit<Region>;
// </snippet:unit-types>
