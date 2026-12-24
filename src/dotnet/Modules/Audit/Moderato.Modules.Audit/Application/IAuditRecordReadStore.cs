using Moderato.Contracts;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit.Application;

internal interface IAuditRecordReadStore
{
    Task<PagedResult<AuditRecordItem>> SearchAsync(AuditRecordsQuery query, CancellationToken cancellationToken);
}
