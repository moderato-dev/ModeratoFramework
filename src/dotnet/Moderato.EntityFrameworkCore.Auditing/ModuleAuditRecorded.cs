using System.Diagnostics.CodeAnalysis;
using Moderato.Auditing.Primitives;

namespace Moderato.EntityFrameworkCore.Auditing;

// The messaging registry allows one publisher per event type: a CLR type per module, with the JSON of
// AuditRecordedIntegrationEvent.
internal sealed record ModuleAuditRecorded<TDbContext> : AuditRecordedIntegrationEvent
{
    [SetsRequiredMembers]
    public ModuleAuditRecorded(AuditRecordedIntegrationEvent payload)
        : base(payload)
    {
    }
}
