using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

/// <summary>
/// Configures the fields of one audited entity type; fields not mentioned are <see cref="AuditFieldMode.Recorded"/>.
/// </summary>
public sealed class AuditEntityBuilder
{
    internal AuditEntityBuilder(AuditLevel level) => Level = level;

    internal AuditLevel Level { get; }

    internal Dictionary<string, AuditFieldMode> Fields { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Records that the field changed, never its values: personal data. Configured here, outside the domain.
    /// </summary>
    /// <param name="field">The field key (<c>iban</c>).</param>
    /// <returns>The same builder.</returns>
    public AuditEntityBuilder ExcludeValue(string field) => Set(field, AuditFieldMode.ValueExcluded);

    /// <summary>Does not audit the field at all: technical fields.</summary>
    /// <param name="field">The field key (<c>lastSeenAt</c>).</param>
    /// <returns>The same builder.</returns>
    public AuditEntityBuilder Ignore(string field) => Set(field, AuditFieldMode.Ignored);

    private AuditEntityBuilder Set(string field, AuditFieldMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        if (!Fields.TryAdd(field, mode))
        {
            throw new ArgumentException($"Field '{field}' is configured twice.", nameof(field));
        }

        return this;
    }
}
