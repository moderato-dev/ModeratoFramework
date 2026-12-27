using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Moderato.Modules.Audit.Application;

namespace Moderato.Modules.Audit.Infrastructure.Database;

internal static class VisibleAuditRecords
{
    // One OR branch per combination of categories and units, not per module: the usual auditor has one or two.
    public static Expression<Func<AuditRecordRow, bool>> Of(AuditRights rights)
    {
        var record = Expression.Parameter(typeof(AuditRecordRow), "record");
        var branches = rights.Granted
            .GroupBy(right => (Categories: string.Join(',', right.Categories), Units: KeyOf(right.Units)))
            .Select(same => Branch(
                [.. same.Select(right => right.Module)],
                same.First().Categories,
                same.First().Units))
            .Select(branch => new ReplaceParameter(branch.Parameters[0], record).Visit(branch.Body));
        return Expression.Lambda<Func<AuditRecordRow, bool>>(
            branches.Aggregate((Expression)Expression.Constant(false), Expression.OrElse),
            record);
    }

    private static Expression<Func<AuditRecordRow, bool>> Branch(
        IReadOnlyList<string> modules,
        IReadOnlyList<string> categories,
        IReadOnlySet<Guid>? units)
    {
        // A security event is of any module: its category decides.
        var isOfAnyModule = categories.Contains(Domain.AuditRecordConstants.SecurityCategory);
        if (units is null)
            return r => categories.Contains(r.Category) && (isOfAnyModule || modules.Contains(r.Module));

        var ids = units.Order().ToArray();
        return r => categories.Contains(r.Category) && (isOfAnyModule || modules.Contains(r.Module))
            && r.UnitId != null && EF.Parameter(ids).Contains(r.UnitId.Value);
    }

    private static string? KeyOf(IReadOnlySet<Guid>? units) => units is null ? null : string.Join(',', units.Order());

    private sealed class ReplaceParameter(
        ParameterExpression from,
        ParameterExpression to
    ) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == from ? to : base.VisitParameter(node);
    }
}
