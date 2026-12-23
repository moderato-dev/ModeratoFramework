using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Moderato.Domain;
using Moderato.Results;

namespace Moderato.EntityFrameworkCore.Concurrency;

/// <summary>
/// Saves an aggregate with optimistic concurrency: the root's version (<c>HasVersion</c>)
/// must still be the version the aggregate was loaded with. Every save increments it, also when only child rows
/// changed. A conflict, including a concurrent delete, is a <see cref="ConcurrencyConflictError"/>.
/// </summary>
public static class VersionedSaveExtensions
{
    /// <summary>Saves all changes of <paramref name="context"/> in one transaction, guarded by the version of
    /// <paramref name="aggregate"/>, which then gets the stored version. The repository's <c>SaveAsync</c> returns
    /// this.</summary>
    /// <exception cref="InvalidOperationException">The row is not tracked, or its type has no version (a
    /// bug).</exception>
    public static async Task<Result<ConcurrencyConflictError>> SaveAggregateAsync<TRow>(
        this DbContext context, TRow row, AggregateRoot aggregate, CancellationToken cancellationToken)
        where TRow : class
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        var saved = await context.SaveVersionedAsync(row, aggregate.Version, cancellationToken).ConfigureAwait(false);
        if (saved.IsFailure)
            return saved.Error;

        ((IVersionedAggregate)aggregate).AcceptStoredVersion(saved.Value);
        return Result.Ok();
    }

    /// <summary>Saves a directly mapped aggregate with all changes of <paramref name="context"/>: a new one (version 0)
    /// is added, a loaded one must still have its loaded version. Changes of its owned child tables raise the version
    /// too.</summary>
    /// <exception cref="InvalidOperationException">A stored aggregate this context does not track (a bug).</exception>
    public static Task<Result<ConcurrencyConflictError>> SaveAggregateAsync<TAggregate>(
        this DbContext context, TAggregate aggregate, CancellationToken cancellationToken)
        where TAggregate : AggregateRoot
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(aggregate);

        if (context.Entry(aggregate).State == EntityState.Detached)
        {
            if (aggregate.Version != 0)
            {
                throw new InvalidOperationException(
                    $"The {typeof(TAggregate).Name} aggregate (version {aggregate.Version}) is not tracked: load it "
                    + "with this context before saving it.");
            }

            context.Add(aggregate);
        }

        return context.SaveAggregateAsync(aggregate, aggregate, cancellationToken);
    }

    /// <summary>Saves all changes of <paramref name="context"/> only if the stored version is still
    /// <paramref name="loadedVersion"/>; the row then gets <c>loadedVersion + 1</c> (1 for a new aggregate).</summary>
    /// <exception cref="InvalidOperationException">The row is not tracked, or its type has no version (a
    /// bug).</exception>
    public static async Task<Result<long, ConcurrencyConflictError>> SaveVersionedAsync<TRow>(
        this DbContext context, TRow row, long loadedVersion, CancellationToken cancellationToken)
        where TRow : class
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(row);

        var entry = context.Entry(row);
        var version = VersionOf(entry);
        var storedVersion = loadedVersion;
        switch (entry.State)
        {
            case EntityState.Added:
                storedVersion = loadedVersion + 1;
                version.CurrentValue = storedVersion;
                break;
            case EntityState.Deleted:
                version.OriginalValue = loadedVersion;
                break;
            case EntityState.Unchanged or EntityState.Modified:
                storedVersion = loadedVersion + 1;
                version.OriginalValue = loadedVersion;
                version.CurrentValue = storedVersion;
                version.IsModified = true;
                break;
            default:
                throw new InvalidOperationException(
                    $"The {entry.Metadata.DisplayName()} row is not tracked: add it, or load it with this context, "
                    + "before saving it.");
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return storedVersion;
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ConcurrencyConflictError();
        }
    }

    private static PropertyEntry<TRow, long> VersionOf<TRow>(EntityEntry<TRow> entry)
        where TRow : class =>
        entry.Metadata.FindAnnotation(
            VersionEntityTypeBuilderExtensions.VersionPropertyAnnotation)?.Value is string name
            ? entry.Property<long>(name)
            : throw new InvalidOperationException(
                $"The {entry.Metadata.DisplayName()} row has no version: configure it with HasVersion(r => r.Version) "
                + "on the aggregate's root row.");
}
