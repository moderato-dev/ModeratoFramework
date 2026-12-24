using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

internal sealed record AuditModulePolicy(string ModuleName, AuditLevel Level, AuditModuleBuilder Builder);
