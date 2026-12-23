using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy;

/// <summary>Marks row types as tenant-owned (tenant column strategy): explicit per row type, no scanning.</summary>
public static class TenantOwnership
{
    /// <summary>The shadow property and column that holds the owning tenant.</summary>
    public const string TenantIdProperty = "TenantId";

    /// <summary>
    /// The name of the tenant query filter. <c>IgnoreQueryFilters</c> may name other filters, never this one.
    /// </summary>
    public const string QueryFilterName = "Moderato.Tenant";

    internal const string TenantOwnedAnnotation = "Moderato:TenantOwned";

    // TenantId.Pattern: at most 63 lowercase ASCII characters.
    private const int TenantIdMaxLength = 63;

    private static readonly Expression<Func<bool>> NotConfigured = () => ThrowNotConfigured();

    /// <summary>Makes <typeparamref name="TRow"/> tenant-owned: an indexed <c>TenantId</c> column stamped on insert, a
    /// query filter on the scope's tenant, and no writes across tenants. Needs <c>options.UseTenantIsolation()</c> and
    /// an <see cref="ITenantIsolatedDbContext"/>.</summary>
    /// <typeparam name="TRow">The row type.</typeparam>
    /// <param name="builder">The row's builder.</param>
    public static EntityTypeBuilder<TRow> IsTenantOwned<TRow>(this EntityTypeBuilder<TRow> builder)
        where TRow : class
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Property<TenantId>(TenantIdProperty)
            .HasConversion<TenantIdConverter>()
            .HasMaxLength(TenantIdMaxLength)
            .IsUnicode(false)
            .IsRequired();
        builder.HasIndex(TenantIdProperty);
        builder.HasAnnotation(TenantOwnedAnnotation, true);

        // Fail closed: a placeholder filter (convention level) that UseTenantIsolation's convention replaces.
        ((IConventionEntityType)builder.Metadata).Builder.HasQueryFilter(
            QueryFilterName,
            Expression.Lambda(NotConfigured.Body, Expression.Parameter(typeof(TRow), "row")),
            fromDataAnnotation: false);
        return builder;
    }

    /// <summary>Makes an owned child table (<c>OwnsMany</c> or <c>OwnsOne</c> with its own table) tenant-owned: stamped
    /// and guarded like its owner, which must be tenant-owned too. No filter of its own: it is loaded only through its
    /// owner.</summary>
    public static OwnedNavigationBuilder<TOwner, TDependent> IsTenantOwned<TOwner, TDependent>(
        this OwnedNavigationBuilder<TOwner, TDependent> builder)
        where TOwner : class
        where TDependent : class
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Property<TenantId>(TenantIdProperty)
            .HasConversion<TenantIdConverter>()
            .HasMaxLength(TenantIdMaxLength)
            .IsUnicode(false)
            .IsRequired();
        builder.HasIndex(TenantIdProperty);
        builder.HasAnnotation(TenantOwnedAnnotation, true);
        return builder;
    }

    internal static bool IsTenantOwned(this IReadOnlyEntityType entityType) =>
        entityType.FindAnnotation(TenantOwnedAnnotation) is not null;

    private static bool ThrowNotConfigured() => throw new InvalidOperationException(
        "Tenant-owned rows (IsTenantOwned) need tenant isolation: call options.UseTenantIsolation() where the "
        + "DbContext is registered.");
}
