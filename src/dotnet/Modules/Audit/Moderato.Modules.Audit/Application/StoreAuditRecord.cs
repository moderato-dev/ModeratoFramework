using Moderato.Auditing.Primitives;
using Moderato.Messaging.Abstractions;
using Moderato.Modules.Audit.Domain;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Audit.Application;

// Delivery is at least once: a record already stored under another message ID is skipped here, a redelivered message by
// the inbox.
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

        if (tenantContext?.TenantId is { } scopeTenant && integrationEvent.TenantId != scopeTenant.Value)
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

        if (record.TenantId == Guid.Empty)
            return "The tenant ID is empty.";

        return TooLong(record.ScopeKey, AuditRecordConstants.KeyMaxLength, "scope key")
            ?? TooLong(record.Module, AuditRecordConstants.KeyMaxLength, "module")
            ?? TooLong(record.EntityType, AuditRecordConstants.KeyMaxLength, "entity type")
            ?? TooLong(record.EntityId, AuditRecordConstants.EntityIdMaxLength, "entity ID")
            ?? TooLong(record.EventKey, AuditRecordConstants.KeyMaxLength, "event key")
            ?? TooLong(record.UserId, AuditRecordConstants.UserIdMaxLength, "user ID")
            ?? TooLong(record.SystemActor, AuditRecordConstants.UserIdMaxLength, "system actor")
            ?? TooLong(record.TriggeredByUserId, AuditRecordConstants.UserIdMaxLength, "triggered-by user ID")
            ?? TooLong(record.Application, AuditRecordConstants.ApplicationMaxLength, "application")
            ?? TooLong(record.Channel, AuditRecordConstants.ChannelMaxLength, "channel")
            ?? TooLong(record.ActingForUserId, AuditRecordConstants.UserIdMaxLength, "acting-for user ID")
            ?? TooLong(record.SessionId, AuditRecordConstants.SessionIdMaxLength, "session ID")
            ?? TooLong(record.TraceId, AuditRecordConstants.TraceIdLength, "trace ID");
    }

    private static string? TooLong(string? value, int maxLength, string what) =>
        value?.Length > maxLength ? $"The {what} is longer than {maxLength} characters." : null;
}
