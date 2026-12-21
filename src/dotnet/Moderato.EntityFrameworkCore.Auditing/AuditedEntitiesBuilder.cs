using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Moderato.EntityFrameworkCore.Auditing;

/// <summary>
/// Which storage rows are audited as which entity type, explicitly (the storage model may differ from the domain model;
/// nothing is scanned). Rows not registered are not audited; their audit columns are still stamped.
/// </summary>
public sealed class AuditedEntitiesBuilder
{
    internal Dictionary<Type, AuditedEntity> Entities { get; } = [];

    /// <summary>
    /// Audits <typeparamref name="TRow"/> as <paramref name="entityType"/>; its level and field modes come from
    /// <c>AddAuditPolicy</c>.
    /// </summary>
    /// <typeparam name="TRow">The storage row (exact CLR type).</typeparam>
    /// <param name="entityType">The entity type key (<c>account</c>), as in the audit policy.</param>
    /// <param name="id">The entity ID of a row; read after the insert, so store-generated keys are real.</param>
    /// <param name="configure">Field keys for properties whose key is not their camelCase name, or
    /// <see langword="null"/>.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The entity type key is empty.</exception>
    /// <exception cref="InvalidOperationException">The row type is registered twice.</exception>
    public AuditedEntitiesBuilder Entity<TRow>(
        string entityType,
        Func<TRow, object> id,
        Action<AuditedEntityBuilder<TRow>>? configure = null)
        where TRow : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentNullException.ThrowIfNull(id);
        if (Entities.TryGetValue(typeof(TRow), out var existing))
        {
            throw new InvalidOperationException(
                $"{typeof(TRow).Name} is already audited as '{existing.EntityType}': register a row type once.");
        }

        var fields = new AuditedEntityBuilder<TRow>();
        configure?.Invoke(fields);
        Entities.Add(typeof(TRow), new AuditedEntity(entityType, row => id((TRow)row), fields.FieldNames));
        return this;
    }
}

/// <summary>Field keys of one audited row type.</summary>
/// <typeparam name="TRow">The storage row.</typeparam>
public sealed class AuditedEntityBuilder<TRow>
    where TRow : class
{
    internal Dictionary<string, string> FieldNames { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Records <paramref name="property"/> under the field key <paramref name="field"/> instead of its camelCase name.
    /// </summary>
    /// <param name="property">The row's property (<c>nameof(AccountRow.IbanNumber)</c>).</param>
    /// <param name="field">The field key (<c>iban</c>), as in the audit policy.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The row has no such property, or the field key is empty.</exception>
    public AuditedEntityBuilder<TRow> Field(string property, string field)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(property);
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        if (typeof(TRow).GetProperty(
            property,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) is null)
        {
            throw new ArgumentException($"{typeof(TRow).Name} has no property '{property}'.", nameof(property));
        }

        FieldNames[property] = field;
        return this;
    }
}

/// <summary>A registered row type: its entity type key, ID and field keys.</summary>
internal sealed class AuditedEntity(
    string entityType,
    Func<object, object> id,
    IReadOnlyDictionary<string, string> fieldNames
)
{
    public string EntityType { get; } = entityType;

    public string FieldName(string property) =>
        fieldNames.TryGetValue(property, out var field) ? field : JsonNamingPolicy.CamelCase.ConvertName(property);

    public string FormatId(object row) => id(row) switch
    {
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        var other => other.ToString() ?? string.Empty,
    };
}
