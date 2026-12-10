namespace Moderato.Auditing.Abstractions;

/// <summary>How much is audited for a module or entity type. Each level includes the ones before it.</summary>
public enum AuditLevel
{
    /// <summary>Nothing.</summary>
    Off,

    /// <summary>Who created, changed or deleted an entity, and when; no field values.</summary>
    Basic,

    /// <summary>Basic plus the field changes (old and new value).</summary>
    Full,

    /// <summary>Full plus reads of the entity (sensitive data).</summary>
    Reads,
}
