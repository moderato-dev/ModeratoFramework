using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.Domain;
using Moderato.Results;

namespace Moderato.EntityFrameworkCore.Concurrency;

/// <summary>What a refused save of <typeparamref name="TAggregate"/> means to the module: a violated unique index is a
/// domain error, registered per index. Keep one <c>static readonly</c> instance in the repository and pass it to
/// <c>SaveAggregateAsync</c>.</summary>
/// <param name="conflict">The error of a version conflict. Leave it out only for a repository method that adds new
/// aggregates: saving a stored one then throws.</param>
public sealed class SaveErrors<TAggregate, TError>(
    Func<ConcurrencyConflictError, TError>? conflict = null
)
    where TAggregate : AggregateRoot
    where TError : notnull
{
    private const int DuplicateKey = 2627;
    private const int DuplicateIndexKey = 2601;

    private readonly Dictionary<string, Func<TAggregate, TError>> _uniqueIndexes = new(
        StringComparer.OrdinalIgnoreCase);

    internal Func<ConcurrencyConflictError, TError>? Conflict { get; } = conflict;

    /// <summary>Maps a violation of the unique index or constraint <paramref name="indexName"/> to the error that
    /// <paramref name="error"/> makes from the refused aggregate. The model must have it under that name
    /// (<c>IsUnique().HasDatabaseName(...)</c>), the same as in the migration.</summary>
    public SaveErrors<TAggregate, TError> OnUniqueIndex(string indexName, Func<TAggregate, TError> error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(indexName);
        ArgumentNullException.ThrowIfNull(error);

        _uniqueIndexes.Add(indexName, error);
        return this;
    }

    internal void RequireIndexesIn(IModel model)
    {
        foreach (var name in _uniqueIndexes.Keys)
        {
            if (!model.GetEntityTypes().Any(entityType => HasUnique(entityType, name)))
            {
                throw new InvalidOperationException(
                    $"The model has no unique index '{name}': add HasIndex(...).IsUnique().HasDatabaseName(\"{name}\") "
                    + $"to the DbContext, or correct the name in the SaveErrors of {typeof(TAggregate).Name}.");
            }
        }
    }

    internal Func<TAggregate, TError>? Find(DbUpdateException exception)
    {
        if (exception.InnerException is not SqlException sqlException)
            return null;

        foreach (var error in sqlException.Errors.Cast<SqlError>()
            .Where(e => e.Number is DuplicateKey or DuplicateIndexKey))
        {
            // The message names the index before the duplicate value, which is input: the first name counts.
            var violated = _uniqueIndexes.Keys
                .Select(name => (Name: name, Position: PositionOf(name, error.Message)))
                .Where(found => found.Position >= 0)
                .OrderBy(found => found.Position)
                .FirstOrDefault();
            if (violated.Name is not null)
                return _uniqueIndexes[violated.Name];
        }

        return null;
    }

    private static bool HasUnique(IEntityType entityType, string name) =>
        entityType.GetIndexes().Any(index => index.IsUnique && IsNamed(index.GetDatabaseName(), name))
        || entityType.GetKeys().Any(key => IsNamed(key.GetName(), name));

    private static bool IsNamed(string? databaseName, string name) =>
        string.Equals(databaseName, name, StringComparison.OrdinalIgnoreCase);

    // SQL Server translates the message, quotes included: match the whole name, not the quotes.
    private static int PositionOf(string name, string message)
    {
        for (var start = 0; start < message.Length; start++)
        {
            start = message.IndexOf(name, start, StringComparison.OrdinalIgnoreCase);
            if (start < 0)
                return -1;

            var end = start + name.Length;
            if ((start == 0 || !IsNamePart(message[start - 1])) && (end == message.Length || !IsNamePart(message[end])))
                return start;
        }

        return -1;
    }

    private static bool IsNamePart(char character) => char.IsLetterOrDigit(character) || character is '_' or '-' or '.';
}
