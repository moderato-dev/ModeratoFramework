using System.Text.Json;
using Moderato.Contracts;
using Moderato.Modules.Audit.Contracts.Queries;

namespace Moderato.Modules.Audit.Contracts.Tests;

public sealed class TheAuditRecordsQuery
{
    [Fact]
    public void Pages_like_every_list()
    {
        var query = new AuditRecordsQuery();

        Assert.IsAssignableFrom<PageRequest>(query);
        Assert.Equal((PageRequest.DefaultPage, PageRequest.DefaultPageSize), (query.Page, query.PageSize));
    }

    [Fact]
    public void Filters_nothing_by_default()
    {
        var query = new AuditRecordsQuery();

        Assert.Equal(
            (null, null, null, null, null, null, null, null, null),
            (
                query.Module,
                query.EntityType,
                query.EntityId,
                query.UserId,
                query.ScopeId,
                query.TraceId,
                query.OccurredFrom,
                query.OccurredBefore,
                query.Action));
    }

    [Fact]
    public void Reads_the_documented_JSON_names()
    {
        var query = JsonSerializer.Deserialize<AuditRecordsQuery>(
            """
            { "application": "assistant", "channel": "mcp", "unitId": "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48",
              "actingForUserId": "user-7", "sessionId": "session-1",
              "systemActor": "system:migrator", "triggeredByUserId": "user-8", "module": "banking", "entityType": "customer", "entityId": "17", "userId": "user-42",
              "scopeId": "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47", "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
              "occurredFrom": "2026-12-01T00:00:00+00:00", "occurredBefore": "2026-12-11T00:00:00+00:00", "action": "changed",
              "page": 2, "pageSize": 10 }
            """,
            JsonSerializerOptions.Web)!;

        Assert.Equal(
            (
                "banking",
                "customer",
                "17",
                "user-42",
                Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47"),
                "4bf92f3577b34da6a3ce929d0e0e4736",
                "changed",
                2,
                10),
            (
                query.Module,
                query.EntityType,
                query.EntityId,
                query.UserId,
                query.ScopeId,
                query.TraceId,
                query.Action,
                query.Page,
                query.PageSize));
        Assert.Equal(
            ("assistant", "mcp", Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48"), "user-7", "session-1"),
            (query.Application, query.Channel, query.UnitId, query.ActingForUserId, query.SessionId));
        Assert.Equal(("system:migrator", "user-8"), (query.SystemActor, query.TriggeredByUserId));
        Assert.Equal(
            (
                new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.Zero)),
            (query.OccurredFrom, query.OccurredBefore));
    }

    [Fact]
    public void The_rights_to_security_events_belong_to_the_identity_module()
    {
        Assert.Equal("identity.audit.read-security", AuditPermissions.SecurityRead);
        Assert.Equal("identity.audit.read-platform-security", AuditPermissions.PlatformSecurityRead);
    }
}
