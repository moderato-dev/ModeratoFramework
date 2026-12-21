using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

/// <summary>Combines the registered module policies.</summary>
internal sealed class AuditPolicy(
    IEnumerable<AuditModulePolicy> modules
) : IAuditPolicy
{
    /// <summary>The level of a module without a policy: who and when is always audited (ADR-0004).</summary>
    public const AuditLevel DefaultLevel = AuditLevel.Basic;

    private readonly Dictionary<string, AuditModulePolicy> _modules =
        modules.ToDictionary(module => module.ModuleName, StringComparer.Ordinal);

    public AuditLevel GetLevel(string moduleName, string entityType)
    {
        if (!_modules.TryGetValue(moduleName, out var module))
        {
            return DefaultLevel;
        }

        return module.Builder.Entities.TryGetValue(entityType, out var entity) ? entity.Level : module.Level;
    }

    public AuditFieldMode GetFieldMode(string moduleName, string entityType, string field) =>
        _modules.TryGetValue(moduleName, out var module)
        && module.Builder.Entities.TryGetValue(entityType, out var entity)
        && entity.Fields.TryGetValue(field, out var mode)
            ? mode
            : AuditFieldMode.Recorded;
}
