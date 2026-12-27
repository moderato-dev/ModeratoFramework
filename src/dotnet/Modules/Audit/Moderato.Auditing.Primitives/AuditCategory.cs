namespace Moderato.Auditing.Primitives;

/// <summary>What kind of audit scope it is; it decides who may read the records and can be filtered.</summary>
public enum AuditCategory
{
    /// <summary>A business action that changes data.</summary>
    Change,

    /// <summary>Somebody looked at sensitive data.</summary>
    Read,

    /// <summary>A security event: sign-in, roles, keys, consent.</summary>
    Security,

    /// <summary>Another important event of the app, such as an export; read with the right for changes.</summary>
    Custom,
}
