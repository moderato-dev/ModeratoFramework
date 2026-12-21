using Microsoft.EntityFrameworkCore;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.Messaging.Abstractions;

namespace Moderato.EntityFrameworkCore.Auditing;

/// <summary>
/// The module's <see cref="IAuditRecordSink"/>: one outbox message per record, staged in the caller's unit of work
/// (same transaction as the change), partitioned per entity so one object's records arrive in order.
/// </summary>
/// <typeparam name="TDbContext">The module's DbContext: makes the published CLR type unique per module.</typeparam>
internal sealed class OutboxAuditRecordSink<TDbContext>(
    IOutbox outbox
) : IAuditRecordSink
    where TDbContext : DbContext
{
    public void Add(AuditRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        outbox.Publish(
            new ModuleAuditRecorded<TDbContext>(AuditRecordedIntegrationEvent.From(record)),
            $"{record.EntityType}:{record.EntityId}");
    }
}
