using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.EntityFrameworkCore;

[SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Created by EF Core's internal service provider (UseTenantIsolation registers it).")]
internal sealed class TenantFilterConventionPlugin(
    ICurrentDbContext currentContext
) : IConventionSetPlugin
{
    public ConventionSet ModifyConventions(ConventionSet conventionSet)
    {
        conventionSet.Add(new TenantFilterConvention(currentContext.Context));
        return conventionSet;
    }
}

// EF Core replaces the DbContext constant in the filter with the one running the query: the cached model reads the
// current tenant. Owned child tables get no filter: they load only through their owner.
internal sealed class TenantFilterConvention(
    DbContext modelContext
) : IModelFinalizingConvention
{
    // EF.Parameter keeps "@marker IS NULL" in SQL, which EF Core folds per value: "TenantId = @tenant" (sargable) or no
    // predicate, never a catch-all OR. The marker is a string: it needs a type mapping of its own.
    private static readonly Expression<Func<object, ITenantIsolatedDbContext, bool>> Template = (row, context) =>
        EF.Parameter(context.TenantIsolation.TenantFilterMarker) == null
        || EF.Property<TenantId>(row, TenantOwnership.TenantIdProperty) == context.TenantIsolation.FilterTenantId;

    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes().Where(e => e.IsTenantOwned() && !e.IsOwned()))
        {
            if (modelContext is not ITenantIsolatedDbContext)
            {
                throw new InvalidOperationException(
                    $"{modelContext.GetType().Name} has tenant-owned rows ({entityType.DisplayName()}) but does not "
                    + "implement "
                    + $"{nameof(ITenantIsolatedDbContext)}: add 'public TenantIsolation TenantIsolation {{ get; }} = "
                        + "new(tenantContext);'.");
            }

            var row = Expression.Parameter(entityType.ClrType, "row");
            var body = new ParameterReplacer(
                    Template.Parameters[0],
                    Expression.Convert(row, typeof(object)),
                    Template.Parameters[1],
                    Expression.Convert(
                        Expression.Constant(modelContext, modelContext.GetType()),
                        typeof(ITenantIsolatedDbContext)))
                .Visit(Template.Body);
            entityType.Builder.HasQueryFilter(TenantOwnership.QueryFilterName, Expression.Lambda(body, row));
        }
    }

    private sealed class ParameterReplacer(
        ParameterExpression row,
        Expression rowReplacement,
        ParameterExpression context,
        Expression contextReplacement
    ) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == row ? rowReplacement : node == context ? contextReplacement : node;
    }
}
