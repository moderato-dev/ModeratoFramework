using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.Primitives;

namespace Moderato.Units.EntityFrameworkCore;

[SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Created by EF Core's internal service provider (UseUnitIsolation registers it).")]
internal sealed class UnitFilterConventionPlugin(
    ICurrentDbContext currentContext
) : IConventionSetPlugin
{
    public ConventionSet ModifyConventions(ConventionSet conventionSet)
    {
        // Before EF Core binds constructors: that error does not name the missing IsUnit().
        conventionSet.ModelFinalizingConventions.Insert(0, new MappedUnitsConvention(currentContext.Context));
        conventionSet.Add(new UnitFilterConvention(currentContext.Context));
        return conventionSet;
    }
}

internal sealed class MappedUnitsConvention(
    DbContext modelContext
) : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        var unmapped = modelBuilder.Metadata.GetEntityTypes().FirstOrDefault(
            entityType => entityType.ClrType.IsSubclassOf(typeof(Unit)) && !entityType.IsUnit());
        if (unmapped is null)
            return;

        throw new InvalidOperationException(
            $"{modelContext.GetType().Name} uses the unit type {unmapped.DisplayName()} without mapping it: add "
            + $"'modelBuilder.Entity<{unmapped.DisplayName()}>().IsUnit();'.");
    }
}

// EF Core replaces the DbContext constant in the filter with the one running the query: the cached model reads the
// current unit.
internal sealed class UnitFilterConvention(
    DbContext modelContext
) : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        var entityTypes = modelBuilder.Metadata.GetEntityTypes().ToList();
        foreach (var unit in entityTypes.Where(entityType => entityType.ClrType.IsSubclassOf(typeof(Unit))))
            CheckUnit(unit);

        foreach (var entityType in entityTypes)
        {
            if (entityType.UnitOwner() is { } owner)
                Isolate(entityType, owner);
        }
    }

    private void CheckUnit(IConventionEntityType unit)
    {
        CheckTenant(unit);
        AddUniqueSlug(unit);
    }

    private void AddUniqueSlug(IConventionEntityType unit)
    {
        string[] within = UnitTypes.ParentOf(unit.ClrType) is not null ? [UnitOwnership.ParentIdProperty]
            : modelContext is ITenantIsolatedDbContext ? [TenantOwnership.TenantIdProperty]
            : [];
        unit.Builder.HasIndex([.. within, nameof(Unit.Slug)])?.IsUnique(true);
    }

    private void Isolate(IConventionEntityType entityType, Type owner)
    {
        if (modelContext is not IUnitIsolatedDbContext)
        {
            throw new InvalidOperationException(
                $"{modelContext.GetType().Name} has unit-owned rows ({entityType.DisplayName()}) but does not "
                + $"implement {nameof(IUnitIsolatedDbContext)}: add 'public UnitIsolation UnitIsolation {{ get; }} = "
                + "new(unitContext);'.");
        }

        if (entityType.BaseType is not null)
        {
            throw new InvalidOperationException(
                $"{entityType.DisplayName()} declares its unit, but shares its rows with {entityType.GetRootType()
                    .DisplayName()}: declare IsOwnedBy<{owner.Name}>() there.");
        }

        CheckTenant(entityType);
        foreach (var stored in entityType.StoredUnits())
        {
            string[] tenant = modelContext is ITenantIsolatedDbContext ? [TenantOwnership.TenantIdProperty] : [];
            entityType.Builder.HasIndex([.. tenant, UnitOwnership.KeyOf(stored)]);
        }

        entityType.Builder.HasQueryFilter(
            UnitOwnership.FilterNameOf(entityType.Name),
            FilterOf(entityType.ClrType, owner));
    }

    private void CheckTenant(IConventionEntityType entityType)
    {
        if (modelContext is ITenantIsolatedDbContext
            && entityType.FindProperty(TenantOwnership.TenantIdProperty) is null)
        {
            throw new InvalidOperationException(
                $"{entityType.DisplayName()} is stored per unit in an app with tenants, but not per tenant: also call "
                + "IsTenantOwned().");
        }
    }

    // row => EF.Property<UnitId>(row, "ProjectId") == context.UnitIsolation.Required(typeof(Project))
    private LambdaExpression FilterOf(Type rowType, Type owner)
    {
        var row = Expression.Parameter(rowType, "row");
        var key = Expression.Call(
            typeof(EF),
            nameof(EF.Property),
            [typeof(UnitId)],
            Expression.Convert(row, typeof(object)),
            Expression.Constant(UnitOwnership.KeyOf(owner)));
        var isolation = Expression.Property(
            Expression.Convert(
                Expression.Constant(modelContext, modelContext.GetType()),
                typeof(IUnitIsolatedDbContext)),
            nameof(IUnitIsolatedDbContext.UnitIsolation));
        var current = Expression.Call(
            isolation,
            nameof(UnitIsolation.Required),
            typeArguments: null,
            Expression.Constant(owner, typeof(Type)));
        return Expression.Lambda(Expression.Equal(key, current), row);
    }
}
