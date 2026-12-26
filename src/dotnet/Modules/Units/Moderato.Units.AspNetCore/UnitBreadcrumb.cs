using Moderato.Units.Primitives;

namespace Moderato.Units.AspNetCore;

/// <summary>The units of the current path, highest first, for the breadcrumb of the shell.</summary>
public sealed record UnitBreadcrumb
{
    /// <summary>One per level.</summary>
    public required IReadOnlyList<UnitBreadcrumbLevel> Levels { get; init; }
}

/// <summary>One level of the current path.</summary>
public sealed record UnitBreadcrumbLevel
{
    /// <summary>The unit type in camelCase, as in the path format: <c>workspace</c>.</summary>
    public required string UnitType { get; init; }

    /// <summary>The unit.</summary>
    public required UnitId Id { get; init; }

    /// <summary>Its readable name in the URL.</summary>
    public required UnitSlug Slug { get; init; }

    /// <summary>The name people read.</summary>
    public required string Name { get; init; }

    /// <summary>Whether it is read-only: archived itself, or with a unit above it.</summary>
    public required bool IsArchived { get; init; }

    /// <summary>Whether the app lists the units of this type (<c>ListWith</c>).</summary>
    public required bool HasList { get; init; }
}

/// <summary>The units next to one level of the current path that the user may see.</summary>
public sealed record UnitOptions
{
    /// <summary>The first ones, by name.</summary>
    public required IReadOnlyList<UnitOption> Items { get; init; }

    /// <summary>Whether there are more: search to find them.</summary>
    public required bool HasMore { get; init; }
}

/// <summary>One unit to jump to.</summary>
public sealed record UnitOption
{
    /// <summary>The unit.</summary>
    public required UnitId Id { get; init; }

    /// <summary>Its readable name in the URL.</summary>
    public required UnitSlug Slug { get; init; }

    /// <summary>The name people read.</summary>
    public required string Name { get; init; }
}
