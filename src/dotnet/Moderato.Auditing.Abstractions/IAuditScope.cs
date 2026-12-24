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

    /// <summary>What kind of action it is; it decides who may read the records.</summary>
    AuditCategory Category { get; }

    /// <summary>The typed parameters of the action key (<c>accountName</c>).</summary>
    IReadOnlyDictionary<string, AuditValue> Parameters { get; }

    /// <summary>App-specific data of the action that the framework has no field for (the model of an AI call); on every
    /// record of the scope.</summary>
    IReadOnlyDictionary<string, AuditValue> Extensions { get; }

    /// <summary>The OpenTelemetry trace ID when the scope began, or <see langword="null"/> outside a trace.</summary>
    string? TraceId { get; }

    /// <summary>Adds app-specific data to the records saved from now on; scopes begun later in this one, messages and
    /// jobs take it along. The same name again replaces the value. Never personal data.</summary>
    /// <param name="name">The name (<c>aiModel</c>).</param>
    /// <param name="value">The value.</param>
    void Extend(string name, AuditValue value);
}
