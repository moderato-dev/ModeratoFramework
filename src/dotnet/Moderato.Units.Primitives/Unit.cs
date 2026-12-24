namespace Moderato.Units.Primitives;

/// <summary>A part of an organisation with its own data. The app declares each unit type by inheriting:
/// <c>public sealed class Workspace : Unit;</c>, and one below it with <see cref="Unit{TParent}"/>.</summary>
public abstract class Unit
{
    /// <summary>The key; never changes.</summary>
    public required UnitId Id { get; init; }
}

/// <summary>A unit below another one: <c>public sealed class Project : Unit&lt;Workspace&gt;;</c>.</summary>
/// <typeparam name="TParent">The unit type one level higher.</typeparam>
public abstract class Unit<TParent> : Unit
    where TParent : Unit
{
    /// <summary>The unit one level higher.</summary>
    public required UnitId ParentId { get; init; }
}
