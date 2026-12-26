using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

/// <summary>
/// Configures the audited entity types of one module; entity types not mentioned use the module's level.
/// </summary>
public sealed class AuditModuleBuilder
{
    internal AuditModuleBuilder()
    {
    }

    internal Dictionary<string, AuditEntityBuilder> Entities { get; } = new(StringComparer.Ordinal);

    /// <summary>Sets the level of an entity type and, optionally, how its fields are audited.</summary>
    /// <param name="entityType">The entity type key (<c>account</c>).</param>
    /// <param name="level">The level.</param>
    /// <param name="configure">Configures the fields, or <see langword="null"/>.</param>
    /// <returns>The same builder.</returns>
    public AuditModuleBuilder Entity(string entityType, AuditLevel level, Action<AuditEntityBuilder>? configure = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        var entity = new AuditEntityBuilder(level);
        configure?.Invoke(entity);
        if (!Entities.TryAdd(entityType, entity))
        {
            throw new ArgumentException($"Entity type '{entityType}' is configured twice.", nameof(entityType));
        }

        return this;
    }
}
