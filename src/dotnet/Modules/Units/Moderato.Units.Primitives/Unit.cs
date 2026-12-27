using Moderato.Results;

namespace Moderato.Units.Primitives;

/// <summary>A part of an organisation with its own data. The app declares each unit type by inheriting it, with a
/// static <c>Create</c> that checks the name: <c>public sealed class Workspace : Unit</c>. One below it inherits
/// <see cref="Unit{TParent}"/>.</summary>
public abstract class Unit
{
    /// <summary>The longest name, in characters.</summary>
    public const int NameMaxLength = 128;

    /// <summary>A new unit, or a stored one that is loaded.</summary>
    /// <param name="id">The key.</param>
    /// <param name="slug">The readable name in URLs.</param>
    /// <param name="name">The name, already checked with <see cref="IsValidName"/>.</param>
    protected Unit(UnitId id, UnitSlug slug, string name)
    {
        Id = id;
        Slug = slug;
        Name = name;
    }

    /// <summary>The key; never changes.</summary>
    public UnitId Id { get; private init; }

    /// <summary>The readable name in URLs, unique within the parent.</summary>
    public UnitSlug Slug { get; private set; }

    /// <summary>The name people read.</summary>
    public string Name { get; private set; }

    /// <summary>Since when the unit itself is archived; the units below it are archived with it, without a date of
    /// their own.</summary>
    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>Whether the unit is archived, itself or with a unit above it: read-only and hidden.</summary>
    public bool IsArchived => ArchivedAt is not null || ArchivedParentId is not null;

    // Set by the repository that loads the unit; null when nothing above it is archived.
    internal UnitId? ArchivedParentId { get; set; }

    /// <summary>Changes the slug, the name or both.</summary>
    /// <param name="slug">The new slug, or the current one.</param>
    /// <param name="name">The new name, or the current one.</param>
    public Result<RenameUnitRuleError> Rename(UnitSlug slug, string name)
    {
        if (!IsValidName(name))
            return new InvalidUnitNameError();

        if (IsArchived)
            return new UnitArchivedError(Id);

        Slug = slug;
        Name = name.Trim();
        return Result.Ok();
    }

    /// <summary>Makes the unit and every unit below it read-only and hidden. Archiving it again changes nothing.
    /// Refused while a unit above it is archived.</summary>
    /// <param name="time">The clock.</param>
    public Result<UnitArchivedError> Archive(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        if (ArchivedParentId is { } parentId)
            return new UnitArchivedError(parentId);

        ArchivedAt ??= time.GetUtcNow();
        return Result.Ok();
    }

    /// <summary>Brings the unit back with everything that was archived with it; a unit below it that was archived on
    /// its own stays archived. Refused while a unit above it is archived.</summary>
    public Result<UnitArchivedError> Restore()
    {
        if (ArchivedParentId is { } parentId)
            return new UnitArchivedError(parentId);

        ArchivedAt = null;
        return Result.Ok();
    }

    /// <summary>Whether a name is not empty and at most <see cref="NameMaxLength"/> characters, without the spaces
    /// around it.</summary>
    /// <param name="name">The name.</param>
    protected static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= NameMaxLength;
}

/// <summary>A unit below another one: <c>public sealed class Project : Unit&lt;Workspace&gt;</c>.</summary>
/// <typeparam name="TParent">The unit type one level higher.</typeparam>
public abstract class Unit<TParent> : Unit
    where TParent : Unit
{
    /// <summary>A new unit, or a stored one that is loaded.</summary>
    /// <param name="id">The key.</param>
    /// <param name="parentId">The unit one level higher.</param>
    /// <param name="slug">The readable name in URLs.</param>
    /// <param name="name">The name, already checked with <see cref="Unit.IsValidName"/>.</param>
    protected Unit(UnitId id, UnitId parentId, UnitSlug slug, string name)
        : base(id, slug, name) => ParentId = parentId;

    /// <summary>The unit one level higher.</summary>
    public UnitId ParentId { get; private init; }
}
