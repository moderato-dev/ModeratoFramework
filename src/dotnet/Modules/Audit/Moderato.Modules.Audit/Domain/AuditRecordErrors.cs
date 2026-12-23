using Moderato.Results;

namespace Moderato.Modules.Audit.Domain;

internal static class AuditRecordErrors
{
    internal sealed record Unreadable(string Problem) : InvalidError("audit.record-unreadable");

    internal sealed record OfOtherTenant(string MessageTenant, string? RecordTenant) : RuleViolationError(
        "audit.record-of-other-tenant");

    internal sealed record OfOtherModule(string Publisher, string RecordModule) : RuleViolationError(
        "audit.record-of-other-module");
}
