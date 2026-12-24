namespace Moderato.Auditing.Primitives;

/// <summary>What happened to the audited entity.</summary>
public enum AuditAction
{
    /// <summary>The entity was created.</summary>
    Created,

    /// <summary>The entity was changed.</summary>
    Changed,

    /// <summary>The entity was deleted.</summary>
    Deleted,

    /// <summary>The entity was read (<see cref="AuditLevel.Reads"/>).</summary>
    Read,

    /// <summary>Nothing changed: an event was recorded (<c>IAuditRecorder</c>).</summary>
    Recorded,
}
