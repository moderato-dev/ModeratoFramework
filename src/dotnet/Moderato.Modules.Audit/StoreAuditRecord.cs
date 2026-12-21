using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.Messaging.Abstractions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Audit;

/// <summary>
/// The record cannot be read or stored (unknown action or value kind, empty ID, a value too long). Dead letter.
/// </summary>
/// <param name="Problem">What is wrong.</param>
internal sealed record UnreadableAuditRecordError(string Problem) : InvalidError("audit.record-unreadable");

/// <summary>
/// The record names another tenant than the message that carried it. Dead letter: never stored for either tenant.
/// </summary>
/// <param name="MessageTenant">The tenant restored from the message.</param>
/// <param name="RecordTenant">The tenant in the record.</param>
internal sealed record AuditRecordOfOtherTenantError(string MessageTenant, string? RecordTenant) : RuleViolationError(
    "audit.record-of-other-tenant");

/// <summary>The record is about another module's entity than the module that published it. Dead letter.</summary>
/// <param name="Publisher">The publishing module (envelope source).</param>
/// <param name="RecordModule">The module in the record.</param>
internal sealed record AuditRecordOfOtherModuleError(string Publisher, string RecordModule) : RuleViolationError(
    "audit.record-of-other-module");

/// <summary>
/// Stores one delivered record, once: delivery is at least once, so a record already stored (same <c>recordId</c>,
/// another message) is skipped; the inbox skips a redelivered message. Runs in the scope the pump restored from the
/// message: in a tenant scope only that tenant's records are accepted; in host scope (host work, host maintenance) the
/// record's tenant is kept.
/// </summary>
internal sealed class StoreAuditRecord(
    AuditDbContext db,
    ITenantContext? tenantContext
) : IIntegrationEventHandler<AuditRecordedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        AuditRecordedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);

        if (!string.Equals(integrationEvent.Module, context.Source, StringComparison.Ordinal))
        {
            return MessageOutcome.Reject(new AuditRecordOfOtherModuleError(context.Source, integrationEvent.Module));
        }

        if (tenantContext?.TenantId is { } scopeTenant && !string.Equals(
            integrationEvent.TenantId,
            scopeTenant.Value,
            StringComparison.Ordinal))
        {
            return MessageOutcome.Reject(
                new AuditRecordOfOtherTenantError(scopeTenant.Value, integrationEvent.TenantId));
        }

        if (Problem(integrationEvent) is { } problem)
        {
            return MessageOutcome.Reject(new UnreadableAuditRecordError(problem));
        }

        if (await db.Records.AnyAsync(r => r.RecordId == integrationEvent.RecordId, cancellationToken).ConfigureAwait(
            false))
        {
            return MessageOutcome.Handled;
        }

        db.Records.Add(ToRow(integrationEvent));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);   // the inbox row commits with it
        return MessageOutcome.Handled;
    }

    private static string? Problem(AuditRecordedIntegrationEvent record)
    {
        try
        {
            _ = record.ToAuditRecord();
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            return exception.Message;
        }

        if (record.TenantId is not null && !TenantId.TryParse(record.TenantId, null, out _))
            return "The tenant ID is not valid.";

        return TooLong(record.ScopeKey, AuditTables.KeyMaxLength, "scope key")
            ?? TooLong(record.Module, AuditTables.KeyMaxLength, "module")
            ?? TooLong(record.EntityType, AuditTables.KeyMaxLength, "entity type")
            ?? TooLong(record.EntityId, AuditTables.EntityIdMaxLength, "entity ID")
            ?? TooLong(record.EventKey, AuditTables.KeyMaxLength, "event key")
            ?? TooLong(record.UserId, AuditTables.UserIdMaxLength, "user ID")
            ?? TooLong(record.TraceId, AuditTables.TraceIdLength, "trace ID");
    }

    private static string? TooLong(string? value, int maxLength, string what) =>
        value?.Length > maxLength ? $"The {what} is longer than {maxLength} characters." : null;

    private static AuditRecordRow ToRow(AuditRecordedIntegrationEvent record) => new()
    {
        RecordId = record.RecordId,
        TenantId = record.TenantId,
        ScopeId = record.ScopeId,
        ParentScopeId = record.ParentScopeId,
        ScopeKey = record.ScopeKey,
        ScopeParameters = JsonSerializer.Serialize(record.ScopeParameters, JsonSerializerOptions.Web),
        TraceId = record.TraceId,
        UserId = record.UserId,
        OccurredAt = record.OccurredAt,
        Module = record.Module,
        EntityType = record.EntityType,
        EntityId = record.EntityId,
        Action = record.Action,
        EventKey = record.EventKey,
        Changes = JsonSerializer.Serialize(record.Changes, JsonSerializerOptions.Web),
    };
}
