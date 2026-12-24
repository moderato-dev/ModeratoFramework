using Moderato.Contracts;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit.Application;

internal interface IAuditRecordReadStore
{
    Task<PagedResult<AuditRecordItem>> SearchAsync(
        AuditRecordsQuery query,
        AuditRights rights,
        CancellationToken cancellationToken);

    Task<AuditScopeTree> GetScopeTreeAsync(Guid scopeId, AuditRights rights, CancellationToken cancellationToken);

    Task<PagedResult<AuditRecordItem>> SearchPlatformSecurityAsync(
        AuditRecordsQuery query,
        CancellationToken cancellationToken);

    Task<PagedResult<AuditRecordItem>> SearchOwnSecurityAsync(
        AuditRecordsQuery query,
        string userId,
        CancellationToken cancellationToken);
}
