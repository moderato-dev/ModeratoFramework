using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Moderato.EntityFrameworkCore.Auditing;

/// <summary>The always-on "created/changed by and when" columns of a row (audit.md: on every aggregate, whatever the
/// audit level). Shadow properties, stamped by the auditing interceptor from <see cref="TimeProvider"/> and
/// <c>ICurrentUser</c>. Read them in a query with <c>EF.Property&lt;DateTimeOffset&gt;(row,
/// AuditColumns.CreatedAt)</c>.</summary>
public static class AuditColumns
{
    /// <summary>When the row was inserted: <c>datetimeoffset NOT NULL</c>.</summary>
    public const string CreatedAt = "CreatedAt";

    /// <summary>
    /// Who inserted it: <c>nvarchar(128) NULL</c>; a user ID (never a name) or a system actor
    /// (<c>system:job:reservations.expire-hold</c>); <see langword="null"/> = an anonymous caller.
    /// </summary>
    public const string CreatedBy = "CreatedBy";

    /// <summary>
    /// When it was last changed (equals <see cref="CreatedAt"/> after the insert): <c>datetimeoffset NOT NULL</c>.
    /// </summary>
    public const string ChangedAt = "ChangedAt";

    /// <summary>Who changed it last, as <see cref="CreatedBy"/>: <c>nvarchar(128) NULL</c>.</summary>
    public const string ChangedBy = "ChangedBy";

    /// <summary>The length of the columns that say who did it.</summary>
    public const int UserIdMaxLength = 128;

    internal const string Annotation = "Moderato:AuditColumns";

    /// <summary>Adds <see cref="CreatedAt"/>, <see cref="CreatedBy"/>, <see cref="ChangedAt"/> and
    /// <see cref="ChangedBy"/> as shadow properties, stamped on every insert and update of the row (registered with
    /// <c>UseEntityFrameworkAuditing</c>).</summary>
    /// <typeparam name="TRow">The storage row.</typeparam>
    /// <param name="builder">The row's builder.</param>
    public static EntityTypeBuilder<TRow> HasAuditColumns<TRow>(this EntityTypeBuilder<TRow> builder)
        where TRow : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.HasAnnotation(Annotation, true);
        builder.Property<DateTimeOffset>(CreatedAt);
        builder.Property<string?>(CreatedBy).HasMaxLength(UserIdMaxLength);
        builder.Property<DateTimeOffset>(ChangedAt);
        builder.Property<string?>(ChangedBy).HasMaxLength(UserIdMaxLength);
        return builder;
    }

    /// <summary>Adds the audit columns to an owned child table (<c>OwnsMany</c>/<c>OwnsOne</c> with its own table),
    /// stamped like the root's: an added child gets created, a changed child changed. Not for owned types stored as
    /// JSON (<c>ToJson()</c>): the owner's row carries those.</summary>
    public static OwnedNavigationBuilder<TOwner, TDependent> HasAuditColumns<TOwner, TDependent>(
        this OwnedNavigationBuilder<TOwner, TDependent> builder)
        where TOwner : class
        where TDependent : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.HasAnnotation(Annotation, true);
        builder.Property<DateTimeOffset>(CreatedAt);
        builder.Property<string?>(CreatedBy).HasMaxLength(UserIdMaxLength);
        builder.Property<DateTimeOffset>(ChangedAt);
        builder.Property<string?>(ChangedBy).HasMaxLength(UserIdMaxLength);
        return builder;
    }

    internal static bool IsAuditColumn(string propertyName) =>
        propertyName is CreatedAt or CreatedBy or ChangedAt or ChangedBy;
}
