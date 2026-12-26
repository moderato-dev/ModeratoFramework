using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Files.EntityFrameworkCore;

// The files table of the module that keeps the records, for the tenant of the scope.
internal sealed class FileRecords(
    string module,
    DbContext db,
    IAuditRecorder audit,
    ITenantContext? tenant
)
{
    public string Module => module;

    public DbContext Db => db;

    public IAuditRecorder Audit => audit;

    public Guid? TenantId => tenant?.TenantId?.Value;

    // The rows can lie in a DbContext without tenant isolation, next to rows of the host itself.
    public IQueryable<FileRow> Rows
    {
        get
        {
            var tenantId = TenantId;
            return db.Set<FileRow>().Where(file => file.TenantId == tenantId);
        }
    }

    public Task<FileRow?> FindAsync(string usedBy, Guid fileId, CancellationToken cancellationToken) =>
        Rows.FirstOrDefaultAsync(file => file.Module == usedBy && file.Id == fileId, cancellationToken);
}
