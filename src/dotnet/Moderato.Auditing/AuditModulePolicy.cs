using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

/// <summary>
/// The audit configuration of one module, registered as a singleton instance by <c>AddAuditPolicy</c>.
/// </summary>
internal sealed record AuditModulePolicy(string ModuleName, AuditLevel Level, AuditModuleBuilder Builder);
