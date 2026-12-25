using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.Abstractions;

/// <summary>Records an event that changes no audited entity, as an audit scope of its own (a child of the current
/// one), about at most one entity (the subject). Resolve it keyed by module name
/// (<c>[FromKeyedServices("banking")] IAuditRecorder audit</c>).</summary>
public interface IAuditRecorder
{
    /// <summary>Adds the event to the module's unit of work: it is stored with the caller's <c>SaveChanges</c>, or not
    /// at all.</summary>
    void Record(
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters = null,
        AuditCategory category = AuditCategory.Custom,
        AuditSubject? subject = null);

    /// <summary>Stores the event at once, apart from the caller's unit of work: for a use case that saves nothing, or
    /// an event that must stay when the use case fails.</summary>
    Task RecordAndSaveAsync(
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters = null,
        AuditCategory category = AuditCategory.Custom,
        AuditSubject? subject = null,
        CancellationToken cancellationToken = default);

    /// <summary>Stores one record of the <em>current</em> scope at once, in its own small transaction apart from the
    /// caller's unit of work: the read audit (the scope says what was read, by whom, through which application). If it
    /// cannot be stored it throws, so the caller must not return the data.</summary>
    /// <param name="entityType">The entity type key that was read (<c>statement</c>).</param>
    /// <param name="entityId">The entity ID when exactly one was read; otherwise <see langword="null"/> (the ids are
    /// on the scope).</param>
    /// <param name="cancellationToken">The token.</param>
    /// <exception cref="InvalidOperationException">There is no current scope.</exception>
    Task RecordCurrentScopeAndSaveAsync(
        string entityType,
        string? entityId = null,
        CancellationToken cancellationToken = default);
}
