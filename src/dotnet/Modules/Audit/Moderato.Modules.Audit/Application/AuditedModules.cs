namespace Moderato.Modules.Audit.Application;

internal sealed record AuditedModules(IReadOnlyList<string> Names);
