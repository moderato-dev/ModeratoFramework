using Moderato.Results;

namespace Moderato.Modules.Audit.Domain;

/// <summary>Why a delivered record is not stored. Every one is a dead letter.</summary>
internal static class AuditRecordErrors
{
    /// <summary>
    /// The record cannot be read or stored (unknown action or value kind, empty ID, a value too long).
    /// </summary>
    /// <param name="Problem">What is wrong.</param>
    internal sealed record Unreadable(string Problem) : InvalidError("audit.record-unreadable");

    /// <summary>
    /// The record names another tenant than the message that carried it: never stored for either tenant.
    /// </summary>
    /// <param name="MessageTenant">The tenant restored from the message.</param>
    /// <param name="RecordTenant">The tenant in the record.</param>
    internal sealed record OfOtherTenant(string MessageTenant, string? RecordTenant) : RuleViolationError(
        "audit.record-of-other-tenant");

    /// <summary>The record is about another module's entity than the module that published it.</summary>
    /// <param name="Publisher">The publishing module (envelope source).</param>
    /// <param name="RecordModule">The module in the record.</param>
    internal sealed record OfOtherModule(string Publisher, string RecordModule) : RuleViolationError(
        "audit.record-of-other-module");
}
