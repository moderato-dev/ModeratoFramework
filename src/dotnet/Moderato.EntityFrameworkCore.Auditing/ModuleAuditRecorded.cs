using System.Diagnostics.CodeAnalysis;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.EntityFrameworkCore.Auditing;

/// <summary>
/// The CLR type one module publishes its audit records as: the messaging registry allows one publisher per event type, so each
/// module's DbContext makes its own. Same JSON as <see cref="AuditRecordedIntegrationEvent"/>, which subscribers use.
/// </summary>
/// <typeparam name="TDbContext">The publishing module's DbContext.</typeparam>
internal sealed record ModuleAuditRecorded<TDbContext> : AuditRecordedIntegrationEvent
{
    [SetsRequiredMembers]
    public ModuleAuditRecorded(AuditRecordedIntegrationEvent payload)
        : base(payload)
    {
    }
}
