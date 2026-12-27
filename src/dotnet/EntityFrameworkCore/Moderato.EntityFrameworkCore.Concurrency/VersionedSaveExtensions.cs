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
            return saved.Failure;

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

    /// <summary>As <c>SaveAggregateAsync(aggregate, ct)</c>, and a violated unique index of <paramref name="errors"/>
    /// is its domain error. Nothing of that save is stored; the context then tracks nothing, so a later save cannot
    /// repeat it. Any other database error is still an exception.</summary>
    /// <exception cref="InvalidOperationException">An index of <paramref name="errors"/> is not in the model, or
    /// <paramref name="aggregate"/> is stored and <paramref name="errors"/> has no conflict error (a bug).</exception>
    public static async Task<Result<TError>> SaveAggregateAsync<TAggregate, TError>(
        this DbContext context,
        TAggregate aggregate,
        SaveErrors<TAggregate, TError> errors,
        CancellationToken cancellationToken)
        where TAggregate : AggregateRoot
        where TError : notnull
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(aggregate);
        ArgumentNullException.ThrowIfNull(errors);

        errors.RequireIndexesIn(context.Model);
        var loadedVersion = aggregate.Version;
        if (loadedVersion != 0 && errors.Conflict is null)
        {
            throw new InvalidOperationException(
                $"The {typeof(TAggregate).Name} aggregate is stored (version {loadedVersion}), so its save can "
                + "conflict: give its SaveErrors the error of a version conflict.");
        }

        try
        {
            var saved = await context.SaveAggregateAsync(aggregate, cancellationToken).ConfigureAwait(false);
            if (saved.IsSuccess)
                return Result.Ok();

            return errors.Conflict is { } conflict
                ? conflict(saved.Error)
                : throw new InvalidOperationException(
                    $"A new {typeof(TAggregate).Name} aggregate cannot conflict: another change of this context did.");
        }
        catch (DbUpdateException exception) when (errors.Find(exception) is { } toError)
        {
            context.ChangeTracker.Clear();
            ((IVersionedAggregate)aggregate).AcceptStoredVersion(loadedVersion);
            return toError(aggregate);
        }
    }

    /// <summary>Adds a new, directly mapped aggregate without saving: the save of the aggregate the use case changes
    /// (<c>SaveAggregateAsync</c>) stores both, this one as version 1. For a repository method that saves a change and
    /// the aggregate created with it in one transaction (ADR-0021).</summary>
    /// <exception cref="InvalidOperationException">The aggregate is stored already (a bug).</exception>
    public static void AddAggregate<TAggregate>(this DbContext context, TAggregate aggregate)
        where TAggregate : AggregateRoot
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(aggregate);
        if (aggregate.Version != 0)
        {
            throw new InvalidOperationException(
                $"The {typeof(TAggregate).Name} aggregate (version {aggregate.Version}) is not new: load it with this "
                + "context and save it.");
        }

        VersionOf(context.Add(aggregate)).CurrentValue = 1;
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
