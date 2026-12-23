using Moderato.Contracts;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit.Application;

/// <summary>
/// Searches the stored records of the scope's tenant (host scope: the records without a tenant), newest first:
/// <c>OccurredAt</c> descending, then store order descending, so equal times keep one order across pages.
/// </summary>
internal interface IAuditRecordReadStore
{
    Task<PagedResult<AuditRecordItem>> SearchAsync(AuditRecordsQuery query, CancellationToken cancellationToken);
}
