using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace Moderato.EntityFrameworkCore.Units;

// Nothing goes past the unit filter but AcrossUnits, and only for the rows it filters itself; ignoring other filters by
// name is allowed.
internal sealed class IgnoreUnitFilterGuard : IQueryExpressionInterceptor
{
    public static readonly IgnoreUnitFilterGuard Instance = new();

    public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData)
    {
        var finder = new Finder(eventData.Context?.Model);
        finder.Visit(queryExpression);
        finder.CheckWidened();
        return queryExpression;
    }

    private sealed class Finder(
        IModel? model
    ) : ExpressionVisitor
    {
        private readonly HashSet<string> _widened = new(StringComparer.Ordinal);
        private readonly List<string> _reached = [];
        private string? _unsupported;

        // The filter is off for the entity type in the whole query, but only the list itself has the new one.
        public void CheckWidened()
        {
            foreach (var entity in _widened)
            {
                if (_reached.Count(name => name == entity) > 1)
                {
                    throw new InvalidOperationException(
                        $"A query with AcrossUnits reaches {entity} a second time (a subquery, a join or a "
                        + "navigation): only the list itself is filtered. Use two queries.");
                }

                if (_unsupported is not null)
                {
                    throw new InvalidOperationException(
                        $"{_unsupported} does not go together with AcrossUnits: it is for reading, with typed "
                        + "includes. Changes run in a scope per unit.");
                }
            }
        }

        protected override Expression VisitExtension(Expression node)
        {
            if (node is not EntityQueryRootExpression root)
                return base.VisitExtension(node);

            Reach(root.EntityType);
            return node;
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            if (node.Expression is { } source && model?.FindEntityType(source.Type) is { } entityType)
            {
                Reach(entityType.FindNavigation(node.Member)?.TargetEntityType
                    ?? entityType.FindSkipNavigation(node.Member)?.TargetEntityType);
            }

            return base.VisitMember(node);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.Method.DeclaringType == typeof(EntityFrameworkQueryableExtensions))
                CheckCall(node);
            else if (node.Method.DeclaringType == typeof(EF) && node.Method.Name == nameof(EF.Property))
                Reach(model?.FindEntityType(ElementOf(node.Type)));

            return base.VisitMethodCall(node);
        }

        private static Type ElementOf(Type type) =>
            type.IsGenericType && type.GetGenericArguments() is [var element] ? element : type;

        private void CheckCall(MethodCallExpression node)
        {
            switch (node.Method.Name)
            {
                case nameof(EntityFrameworkQueryableExtensions.IgnoreQueryFilters):
                    if (node.Arguments is [_, ConstantExpression { Value: WidenedUnitFilter widened }])
                        _widened.Add(widened.EntityName);
                    else if (!NamesOtherFiltersOnly(node))
                        throw PastTheFilter();
                    break;
                case nameof(EntityFrameworkQueryableExtensions.ExecuteUpdate)
                    or nameof(EntityFrameworkQueryableExtensions.ExecuteDelete):
                case nameof(EntityFrameworkQueryableExtensions.Include) when node.Arguments[1].Type == typeof(string):
                    _unsupported = node.Method.Name;
                    break;
            }
        }

        private void Reach(IReadOnlyEntityType? entityType)
        {
            if (entityType is not null)
                _reached.Add(entityType.GetRootType().Name);
        }

        private static InvalidOperationException PastTheFilter() => new(
            $"IgnoreQueryFilters would drop the unit filter ('{UnitOwnership.QueryFilterName}'). Name the filters to "
            + "ignore, e.g. IgnoreQueryFilters([\"SoftDelete\"]). A list over several units: AcrossUnits(visible); "
            + "other work over several units runs in a scope per unit.");

        private static bool NamesOtherFiltersOnly(MethodCallExpression node) =>
            node.Arguments is [_, ConstantExpression { Value: IEnumerable<string> names }]
            && !names.Any(name => name.StartsWith(UnitOwnership.QueryFilterName, StringComparison.Ordinal));
    }
}
