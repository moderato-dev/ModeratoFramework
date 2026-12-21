using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

/// <summary>
/// The configured audit levels, per module, entity type and field. Read by the infrastructure that writes audit
/// records.
/// </summary>
public interface IAuditPolicy
{
    /// <summary>
    /// The level of an entity type; falls back to the module's level, then to <see cref="AuditLevel.Basic"/>.
    /// </summary>
    /// <param name="moduleName">The module name (<c>banking</c>).</param>
    /// <param name="entityType">The entity type key (<c>account</c>).</param>
    /// <returns>The level.</returns>
    AuditLevel GetLevel(string moduleName, string entityType);

    /// <summary>How a field is audited; <see cref="AuditFieldMode.Recorded"/> unless configured.</summary>
    /// <param name="moduleName">The module name.</param>
    /// <param name="entityType">The entity type key.</param>
    /// <param name="field">The field key (<c>iban</c>).</param>
    /// <returns>The mode.</returns>
    AuditFieldMode GetFieldMode(string moduleName, string entityType, string field);
}
