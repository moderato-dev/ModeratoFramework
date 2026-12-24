using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Moderato.EntityFrameworkCore.Units;

// Nothing goes past the unit filter; ignoring other filters by name is allowed.
internal sealed class IgnoreUnitFilterGuard : IQueryExpressionInterceptor
{
    public static readonly IgnoreUnitFilterGuard Instance = new();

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
                    $"IgnoreQueryFilters would drop the unit filter ('{UnitOwnership.QueryFilterName}'). Name the "
                    + "filters to ignore, e.g. IgnoreQueryFilters([\"SoftDelete\"]); work over several units runs in a "
                    + "scope per unit.");
            }

            return base.VisitMethodCall(node);
        }

        private static bool NamesOtherFiltersOnly(MethodCallExpression node) =>
            node.Arguments is [_, ConstantExpression { Value: IEnumerable<string> names }]
            && !names.Contains(UnitOwnership.QueryFilterName, StringComparer.Ordinal);
    }
}
