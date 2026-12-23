using Moderato.Auditing.Primitives;
using Moderato.Messaging.Abstractions;
using Moderato.Modules.Audit.Domain;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Audit.Application;

/// <summary>
/// Stores one delivered record, once: delivery is at least once, so a record already stored (same <c>recordId</c>,
/// another message) is skipped; the inbox skips a redelivered message. Runs in the scope the pump restored from the
/// message: in a tenant scope only that tenant's records are accepted; in host scope (host work, host maintenance) the
/// record's tenant is kept.
/// </summary>
internal sealed class StoreAuditRecord(
    IAuditRecordStore records,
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
            return MessageOutcome.Reject(new AuditRecordErrors.OfOtherModule(context.Source, integrationEvent.Module));
        }

        if (tenantContext?.TenantId is { } scopeTenant && !string.Equals(
            integrationEvent.TenantId,
            scopeTenant.Value,
            StringComparison.Ordinal))
        {
            return MessageOutcome.Reject(
                new AuditRecordErrors.OfOtherTenant(scopeTenant.Value, integrationEvent.TenantId));
        }

        if (Problem(integrationEvent) is { } problem)
        {
            return MessageOutcome.Reject(new AuditRecordErrors.Unreadable(problem));
        }

        if (!await records.ContainsAsync(integrationEvent.RecordId, cancellationToken).ConfigureAwait(false))
            await records.AddAsync(integrationEvent, cancellationToken).ConfigureAwait(false);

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

        return TooLong(record.ScopeKey, AuditRecordConstants.KeyMaxLength, "scope key")
            ?? TooLong(record.Module, AuditRecordConstants.KeyMaxLength, "module")
            ?? TooLong(record.EntityType, AuditRecordConstants.KeyMaxLength, "entity type")
            ?? TooLong(record.EntityId, AuditRecordConstants.EntityIdMaxLength, "entity ID")
            ?? TooLong(record.EventKey, AuditRecordConstants.KeyMaxLength, "event key")
            ?? TooLong(record.UserId, AuditRecordConstants.UserIdMaxLength, "user ID")
            ?? TooLong(record.TraceId, AuditRecordConstants.TraceIdLength, "trace ID");
    }

    private static string? TooLong(string? value, int maxLength, string what) =>
        value?.Length > maxLength ? $"The {what} is longer than {maxLength} characters." : null;
}
