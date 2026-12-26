using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Units.EntityFrameworkCore;

// An archived unit is read-only (ADR-0065), whoever writes: a request, a job, a message handler. For SaveChanges
// (UnitWriteGuard) and, as an interceptor, for ExecuteUpdate and ExecuteDelete.
internal sealed class ArchivedUnitGuard : DbCommandInterceptor
{
    public static readonly ArchivedUnitGuard Instance = new();

    public static void Check(DbContext? context)
    {
        var written = WrittenUnits(context);
        if (written.Count > 0 && TreeOf(context!) is { } tree)
            Refuse(tree.GetNow(), written);
    }

    public static async ValueTask CheckAsync(DbContext? context, CancellationToken cancellationToken)
    {
        var written = WrittenUnits(context);
        if (written.Count > 0 && TreeOf(context!) is { } tree)
            Refuse(await tree.GetAsync(cancellationToken).ConfigureAwait(false), written);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        var written = WrittenUnits(command, eventData);
        if (written.Count > 0 && TreeOf(eventData.Context!) is { } tree)
            Refuse(tree.GetNow(), written);

        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var written = WrittenUnits(command, eventData);
        if (written.Count > 0 && TreeOf(eventData.Context!) is { } tree)
            Refuse(await tree.GetAsync(cancellationToken).ConfigureAwait(false), written);

        return result;
    }

    private static void Refuse(UnitTree tree, HashSet<UnitId> written)
    {
        foreach (var unit in written)
        {
            if (tree.IsArchived(unit))
                throw new UnitArchivedException(unit);
        }
    }

    // UnitWriteGuard already made sure that the rows belong to the units of the scope.
    private static HashSet<UnitId> WrittenUnits(DbContext? context) =>
        context is not IUnitIsolatedDbContext { UnitIsolation: { } isolation } ? []
            : context.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(entry => entry.Metadata.GetRootType().UnitOwner())
                .OfType<Type>()
                .Distinct()
                .Select(isolation.Required)
                .ToHashSet();

    // The command names the table it changes; one that only reads a unit's table next to it is refused too.
    private static HashSet<UnitId> WrittenUnits(DbCommand command, CommandEventData eventData)
    {
        if (eventData.CommandSource is not (CommandSource.ExecuteUpdate or CommandSource.ExecuteDelete)
            || eventData.Context is not IUnitIsolatedDbContext { UnitIsolation: { } isolation })
        {
            return [];
        }

        var sql = eventData.Context.GetService<ISqlGenerationHelper>();
        return eventData.Context.Model.GetEntityTypes()
            .Where(entityType => entityType.UnitOwner() is not null
                && entityType.GetTableName() is { } table
                && command.CommandText.Contains(sql.DelimitIdentifier(table), StringComparison.Ordinal))
            .Select(entityType => entityType.UnitOwner()!)
            .Distinct()
            .Select(isolation.Required)
            .ToHashSet();
    }

    // None for a DbContext outside dependency injection, or in an app that does not say where its units are stored.
    private static IUnitTree? TreeOf(DbContext context) => context.GetService<IDbContextOptions>()
        .FindExtension<CoreOptionsExtension>()?.ApplicationServiceProvider?.GetService<IUnitTree>();
}
