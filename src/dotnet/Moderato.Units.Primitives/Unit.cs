namespace Moderato.Units.Primitives;

/// <summary>A part of an organisation with its own data. The app declares each unit type by inheriting:
/// <c>public sealed class Workspace : Unit;</c>, and one below it with <see cref="Unit{TParent}"/>.</summary>
public abstract class Unit
{
    /// <summary>The key; never changes.</summary>
    public required UnitId Id { get; init; }

    /// <summary>The readable name in URLs, unique within the parent. Renamed through <c>IUnits</c>.</summary>
    public required UnitSlug Slug { get; init; }

    /// <summary>The name people read.</summary>
    public required string Name { get; init; }

    /// <summary>Since when the unit is archived: read-only and hidden, with every unit below it. Set through
    /// <c>IUnits</c>.</summary>
    public DateTimeOffset? ArchivedAt { get; init; }
}

/// <summary>A unit below another one: <c>public sealed class Project : Unit&lt;Workspace&gt;;</c>.</summary>
/// <typeparam name="TParent">The unit type one level higher.</typeparam>
public abstract class Unit<TParent> : Unit
    where TParent : Unit
{
    /// <summary>The unit one level higher.</summary>
    public required UnitId ParentId { get; init; }
}
