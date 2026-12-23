using Moderato.Auditing.Primitives;

namespace Moderato.Modules.Audit.Application;

internal interface IAuditRecordStore
{
    Task<bool> ContainsAsync(Guid recordId, CancellationToken cancellationToken);

    /// <summary>Stores the record in the transaction of the message being handled.</summary>
    Task AddAsync(AuditRecordedIntegrationEvent record, CancellationToken cancellationToken);
}
