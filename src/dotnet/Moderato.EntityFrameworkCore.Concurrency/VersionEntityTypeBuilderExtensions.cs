using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Domain;

namespace Moderato.EntityFrameworkCore.Concurrency;

/// <summary>Configures the version column of an aggregate's root table.</summary>
public static class VersionEntityTypeBuilderExtensions
{
    internal const string VersionPropertyAnnotation = "Moderato:VersionProperty";

    /// <summary>
    /// Makes <paramref name="version"/> the row's optimistic-concurrency version: a <c>bigint</c> concurrency token
    /// that the application increments on every save of the aggregate (<see cref="VersionedSaveExtensions"/>), never
    /// the database. Configure it on the aggregate's root row only; child rows are guarded by the root's version.
    /// </summary>
    /// <typeparam name="TRow">The root row type.</typeparam>
    /// <param name="builder">The row's builder.</param>
    /// <param name="version">The version property, e.g. <c>r =&gt; r.Version</c>.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static EntityTypeBuilder<TRow> HasVersion<TRow>(
        this EntityTypeBuilder<TRow> builder,
        Expression<Func<TRow, long>> version)
        where TRow : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(version);

        var property = builder.Property(version).IsConcurrencyToken().ValueGeneratedNever();
        builder.HasAnnotation(VersionPropertyAnnotation, property.Metadata.Name);
        return builder;
    }

    /// <summary>
    /// Maps an aggregate directly (ADR-0050): <see cref="AggregateRoot.Version"/> becomes the optimistic-concurrency
    /// version (as <see cref="HasVersion{TRow}(EntityTypeBuilder{TRow}, Expression{Func{TRow, long}})"/>) and
    /// <see cref="AggregateRoot.Events"/> is not mapped. Save it with
    /// <see cref="VersionedSaveExtensions.SaveAggregateAsync{TAggregate}(DbContext, TAggregate, CancellationToken)"/>.
    /// </summary>
    /// <typeparam name="TAggregate">The aggregate type.</typeparam>
    /// <param name="builder">The aggregate's builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static EntityTypeBuilder<TAggregate> HasVersion<TAggregate>(this EntityTypeBuilder<TAggregate> builder)
        where TAggregate : AggregateRoot
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Ignore(a => a.Events);
        return builder.HasVersion(a => a.Version);
    }
}
