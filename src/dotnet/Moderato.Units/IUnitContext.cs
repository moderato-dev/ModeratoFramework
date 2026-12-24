namespace Moderato.Units;

/// <summary>The unit of the current DI scope, read-only. Set once per scope by the edge that knows it
/// (<see cref="UnitContextAccessor"/>). Domain and application code never use it; infrastructure does (the database
/// filter).</summary>
public interface IUnitContext
{
    /// <summary>The unit with the units above it; <see langword="null"/> when the scope is in no unit.</summary>
    UnitPath? Path { get; }
}
