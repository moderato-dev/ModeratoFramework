using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Units.Primitives;

namespace Moderato.Units.EntityFrameworkCore;

/// <summary>Declares the level of an entity: the unit type that owns its rows, or none. Explicit per entity.</summary>
public static class UnitOwnership
{
    /// <summary>
    /// The name of the unit query filter; the filter of one entity is <c>Moderato.Unit:&lt;entity&gt;</c>.
    /// <c>IgnoreQueryFilters</c> may name other filters, never this one.
    /// </summary>
    public const string QueryFilterName = "Moderato.Unit";

    internal const string OwnerAnnotation = "Moderato:UnitOwner";
    internal const string HighestStoredAnnotation = "Moderato:HighestStoredUnit";
    internal const string SharedAnnotation = "Moderato:SharedAcrossUnits";
    internal const string UnitAnnotation = "Moderato:Unit";

    // Read by Moderato.Auditing.EntityFrameworkCore: the column is never a field in the audit log.
    internal const string NotAuditedAnnotation = "Moderato:NotAudited";

    internal const string ParentIdProperty = "ParentId";
    internal const string FormerSlugsProperty = "FormerSlugs";

    private const int SlugMaxLength = 63;

    private static readonly Expression<Func<bool>> NotConfigured = () => ThrowNotConfigured();

    /// <summary>Makes the rows owned by a <typeparamref name="TUnit"/>: an indexed key column (<see cref="KeyOf"/>)
    /// stamped on insert, a query filter on the scope's unit, and no writes across units. Needs
    /// <c>options.UseUnitIsolation()</c> and an <see cref="IUnitIsolatedDbContext"/>.</summary>
    /// <typeparam name="TUnit">The unit type of this entity's level.</typeparam>
    /// <param name="builder">The entity's builder.</param>
    public static UnitOwnedBuilder IsOwnedBy<TUnit>(this EntityTypeBuilder builder)
        where TUnit : Unit
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (builder.Metadata.UnitOwner() is { } other && other != typeof(TUnit))
        {
            throw new InvalidOperationException(
                $"{builder.Metadata.DisplayName()} is already owned by a {other.Name}: an entity has one level.");
        }

        AddKey(builder, typeof(TUnit));
        builder.HasAnnotation(OwnerAnnotation, typeof(TUnit));

        // Fail closed: a placeholder filter (convention level) that UseUnitIsolation's convention replaces.
        ((IConventionEntityType)builder.Metadata).Builder.HasQueryFilter(
            FilterNameOf(builder.Metadata.Name),
            Expression.Lambda(NotConfigured.Body, Expression.Parameter(builder.Metadata.ClrType, "row")),
            fromDataAnnotation: false);
        return new UnitOwnedBuilder(builder, typeof(TUnit));
    }

    /// <summary>Declares that the rows belong to no unit: every unit of the tenant (or the app) reads and changes
    /// them.</summary>
    /// <param name="builder">The entity's builder.</param>
    public static EntityTypeBuilder IsSharedAcrossUnits(this EntityTypeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.HasAnnotation(SharedAnnotation, true);
    }

    /// <summary>Maps a unit type: its key, slug (unique within the parent, or the tenant), name, <c>ArchivedAt</c>,
    /// <c>FormerSlugs</c> and, below another unit type, a foreign key to the parent, which is mapped in
    /// the same DbContext. With tenants also call <c>IsTenantOwned()</c>.</summary>
    /// <typeparam name="TUnit">The unit type.</typeparam>
    /// <param name="builder">The unit's builder.</param>
    public static EntityTypeBuilder<TUnit> IsUnit<TUnit>(this EntityTypeBuilder<TUnit> builder)
        where TUnit : Unit
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Property(unit => unit.Id).HasConversion<UnitIdConverter>().ValueGeneratedNever();
        builder.HasKey(unit => unit.Id);
        builder.Property(unit => unit.Slug).HasConversion<UnitSlugConverter>().HasMaxLength(SlugMaxLength)
            .IsUnicode(false).IsConcurrencyToken();
        builder.Property(unit => unit.Name).HasMaxLength(Unit.NameMaxLength);
        builder.Property(unit => unit.ArchivedAt).IsConcurrencyToken();
        builder.Property<string?>(FormerSlugsProperty).HasColumnType("varchar(max)").IsUnicode(false)
            .HasAnnotation(NotAuditedAnnotation, true);
        builder.HasAnnotation(UnitAnnotation, true);
        if (UnitTypes.ParentOf(typeof(TUnit)) is { } parent)
        {
            builder.Property<UnitId>(ParentIdProperty).HasConversion<UnitIdConverter>().IsRequired();
            builder.HasOne(parent).WithMany().HasForeignKey(ParentIdProperty).OnDelete(DeleteBehavior.Restrict);
        }

        return builder;
    }

    /// <summary>The property and column that holds the owning <typeparamref name="TUnit"/>, for an index of the app:
    /// <c>ProjectId</c>.</summary>
    /// <typeparam name="TUnit">The unit type.</typeparam>
    public static string KeyOf<TUnit>()
        where TUnit : Unit => KeyOf(typeof(TUnit));

    /// <summary>Whether the entity says where it belongs: owned by a unit type, shared across units, or a unit
    /// itself.</summary>
    /// <param name="entityType">The entity.</param>
    public static bool DeclaresUnit(this IReadOnlyEntityType entityType)
    {
        ArgumentNullException.ThrowIfNull(entityType);
        var root = entityType.GetRootType();
        return root.UnitOwner() is not null
            || root.FindAnnotation(SharedAnnotation) is not null
            || root.IsUnit();
    }

    // One name per entity: a list over units widens its own rows, never those of another entity in the query.
    internal static string FilterNameOf(string entityName) => $"{QueryFilterName}:{entityName}";

    internal static string KeyOf(Type unitType) => $"{unitType.Name}Id";

    internal static void AddKey(EntityTypeBuilder builder, Type unitType) =>
        builder.Property<UnitId>(KeyOf(unitType)).HasConversion<UnitIdConverter>().IsRequired();

    internal static bool IsUnit(this IReadOnlyEntityType entityType) =>
        entityType.FindAnnotation(UnitAnnotation) is not null;

    internal static Type? UnitOwner(this IReadOnlyEntityType entityType) =>
        entityType.FindAnnotation(OwnerAnnotation)?.Value as Type;

    // The own unit first, then the stored higher ones, nearest first.
    internal static IReadOnlyList<Type> StoredUnits(this IReadOnlyEntityType entityType)
    {
        if (entityType.UnitOwner() is not { } owner)
            return [];

        if (entityType.FindAnnotation(HighestStoredAnnotation)?.Value is not Type highest)
            return [owner];

        var above = UnitTypes.Above(owner);
        return [owner, .. above.TakeWhile(unitType => unitType != highest), highest];
    }

    private static bool ThrowNotConfigured() => throw new InvalidOperationException(
        "Unit-owned rows (IsOwnedBy) need unit isolation: call options.UseUnitIsolation() where the DbContext is "
        + "registered.");
}
