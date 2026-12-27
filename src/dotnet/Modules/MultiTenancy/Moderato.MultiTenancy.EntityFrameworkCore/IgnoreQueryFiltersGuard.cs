using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Moderato.MultiTenancy.EntityFrameworkCore;

// TenantIsolation.BypassForHostMaintenance is the only way past the tenant filter; ignoring other filters by name is
// allowed.
internal sealed class IgnoreQueryFiltersGuard : IQueryExpressionInterceptor
{
    public static readonly IgnoreQueryFiltersGuard Instance = new();

    public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData)
    {
        new Finder().Visit(queryExpression);
        return queryExpression;
    }

    private sealed class Finder : ExpressionVisitor
    {
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.Method.DeclaringType == typeof(EntityFrameworkQueryableExtensions)
                && node.Method.Name == nameof(EntityFrameworkQueryableExtensions.IgnoreQueryFilters)
                && !NamesOtherFiltersOnly(node))
            {
                throw new InvalidOperationException(
                    $"IgnoreQueryFilters would drop the tenant filter ('{TenantOwnership.QueryFilterName}'). Name the "
                    + "filters to ignore, "
                    + "e.g. IgnoreQueryFilters([\"SoftDelete\"]); cross-tenant maintenance uses "
                        + "TenantIsolation.BypassForHostMaintenance(reason).");
            }

            return base.VisitMethodCall(node);
        }

        private static bool NamesOtherFiltersOnly(MethodCallExpression node) =>
            node.Arguments is [_, ConstantExpression { Value: IEnumerable<string> names }]
            && !names.Contains(TenantOwnership.QueryFilterName, StringComparer.Ordinal);
    }
}
