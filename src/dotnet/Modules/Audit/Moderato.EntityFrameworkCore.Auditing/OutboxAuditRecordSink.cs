using Microsoft.EntityFrameworkCore;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.Messaging.Abstractions;

namespace Moderato.EntityFrameworkCore.Auditing;

// Partitioned per entity, so one object's records arrive in order.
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
            record.EntityId is null ? null : $"{record.EntityType}:{record.EntityId}");
    }
}
