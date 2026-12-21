using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.Abstractions;

/// <summary>
/// A business action being audited (<c>audit.accounts.opened</c>), like an OpenTelemetry activity: ambient while it is
/// open, its records are children of it. Dispose it to end it; the parent scope (if any) becomes current again.
/// </summary>
public interface IAuditScope : IDisposable
{
    /// <summary>The scope ID.</summary>
    AuditScopeId Id { get; }

    /// <summary>
    /// The scope this one runs in: a synchronous caller, or the scope that published the message or scheduled the job.
    /// </summary>
    AuditScopeId? ParentId { get; }

    /// <summary>The business action key, translated on read (<c>audit.accounts.opened</c>).</summary>
    string Key { get; }

    /// <summary>The typed parameters of the action key (<c>accountName</c>).</summary>
    IReadOnlyDictionary<string, AuditValue> Parameters { get; }

    /// <summary>The OpenTelemetry trace ID when the scope began, or <see langword="null"/> outside a trace.</summary>
    string? TraceId { get; }
}
