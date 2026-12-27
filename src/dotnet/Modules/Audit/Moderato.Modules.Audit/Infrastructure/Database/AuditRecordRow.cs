namespace Moderato.Modules.Audit.Infrastructure.Database;

internal sealed class AuditRecordRow
{
    public long Sequence { get; set; }

    public Guid RecordId { get; set; }

    public Guid? TenantId { get; set; }

    public Guid ScopeId { get; set; }

    public Guid? ParentScopeId { get; set; }

    public required string ScopeKey { get; set; }

    public required string Category { get; set; }

    public required string ScopeParameters { get; set; }

    public string? TraceId { get; set; }

    public string? UserId { get; set; }

    public string? SystemActor { get; set; }

    public string? TriggeredByUserId { get; set; }

    public string? Application { get; set; }

    public string? Channel { get; set; }

    public Guid? UnitId { get; set; }

    public string? ActingForUserId { get; set; }

    public string? SessionId { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public required string Module { get; set; }

    public string? EntityType { get; set; }

    public string? EntityId { get; set; }

    public required string Action { get; set; }

    public string? EventKey { get; set; }

    public required string Changes { get; set; }

    public string? Extensions { get; set; }
}
