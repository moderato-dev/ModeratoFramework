using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

/// <summary>
/// Where a module's audit records go: implemented by the module's persistence, which adds them to its outbox so they
/// commit in the same transaction as the change (ADR-0004). Synchronous on purpose: it only enlists, the save commits.
/// </summary>
public interface IAuditRecordSink
{
    /// <summary>Adds a record to the pending unit of work.</summary>
    /// <param name="record">The record.</param>
    void Add(AuditRecord record);
}
