using System.Text.Json;

namespace Moderato.Auditing.Primitives.Tests;

/// <summary>The wire contract between every module's outbox and the central audit module.</summary>
public sealed class TheAuditRecordedIntegrationEvent
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(1));

    private static readonly AuditRecord Record = new()
    {
        Id = Guid.CreateVersion7(Now),
        ScopeId = new AuditScopeId(Guid.CreateVersion7(Now)),
        ParentScopeId = new AuditScopeId(Guid.CreateVersion7(Now)),
        ScopeKey = "audit.accounts.renamed",
        ScopeParameters = new Dictionary<string, AuditValue>
        {
            ["text"] = "Holiday savings",
            ["count"] = 7,
            ["amount"] = 12.50m,
            ["isClosed"] = false,
            ["id"] = Guid.CreateVersion7(Now),
            ["at"] = Now,
            ["on"] = new DateOnly(2026, 12, 10),
        },
        Category = AuditCategory.Custom,
        TraceId = "4bf92f3577b34da6a3ce929d0e0e4736",
        UserId = "user-42",
        SystemActor = "system:job:nightly-import",
        TriggeredByUserId = "user-8",
        TenantId = Guid.Parse(TestTenants.Acme),
        Application = "assistant",
        Channel = "mcp",
        UnitId = Guid.CreateVersion7(Now),
        ActingForUserId = "user-7",
        SessionId = "session-1",
        OccurredAt = Now,
        ModuleName = "banking",
        EntityType = "account",
        EntityId = "17",
        Action = AuditAction.Changed,
        EventKey = "audit.events.account-renamed",
        Changes = [
            new AuditFieldChange("name", "Savings", "Holiday savings"),
            new AuditFieldChange("closedOn", null, new DateOnly(2026, 12, 10)),
            AuditFieldChange.ValueExcluded("iban"),
            new AuditFieldChange("cards.limit", 200m, 250m) { Row = new AuditChildRow("7", AuditAction.Changed) }
        ],
        Extensions = new Dictionary<string, AuditValue> { ["aiModel"] = "large" },
    };

    [Fact]
    public void Carries_every_field_of_the_record_and_converts_back()
    {
        var json = JsonSerializer.Serialize(AuditRecordedIntegrationEvent.From(Record), JsonSerializerOptions.Web);

        var back = JsonSerializer.Deserialize<AuditRecordedIntegrationEvent>(
            json,
            JsonSerializerOptions.Web)!.ToAuditRecord();

        Assert.Equal(
            Record with
            {
                ScopeParameters = back.ScopeParameters,
                Changes = back.Changes,
                Extensions = back.Extensions
            },
            back);
        Assert.Equal(Record.Extensions, back.Extensions);
        Assert.Equal(
            Record.ScopeParameters.OrderBy(p => p.Key, StringComparer.Ordinal),
            back.ScopeParameters.OrderBy(p => p.Key, StringComparer.Ordinal));
        Assert.Equal(Record.Changes, back.Changes);
    }

    [Fact]
    public void Writes_typed_values_as_kind_and_invariant_text()
    {
        var message = AuditRecordedIntegrationEvent.From(Record);

        Assert.Equal(
            [
                ("amount", "number", "12.50"),
                ("at", "timestamp", "2026-12-10T09:00:00.0000000+01:00"),
                ("count", "wholeNumber", "7"),
                ("id", "identifier", Record.ScopeParameters["id"].Value.ToString()!),
                ("isClosed", "flag", "false"),
                ("on", "date", "2026-12-10"),
                ("text", "text", "Holiday savings"),
            ],
            message.ScopeParameters.OrderBy(p => p.Key, StringComparer.Ordinal).Select(
                p => (p.Key, p.Value.Kind, p.Value.Value)));
    }

    [Fact]
    public void Writes_the_documented_JSON_names()
    {
        using var json = JsonDocument.Parse(
            JsonSerializer.Serialize(AuditRecordedIntegrationEvent.From(Record), JsonSerializerOptions.Web));

        Assert.Equal(
            [
                "recordId",
                "scopeId",
                "parentScopeId",
                "scopeKey",
                "scopeParameters",
                "category",
                "traceId",
                "userId",
                "systemActor",
                "triggeredByUserId",
                "tenantId",
                "application",
                "channel",
                "unitId",
                "actingForUserId",
                "sessionId",
                "occurredAt",
                "module",
                "entityType",
                "entityId",
                "action",
                "eventKey",
                "changes",
                "extensions"],
            json.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal("changed", json.RootElement.GetProperty("action").GetString());
        var excluded = json.RootElement.GetProperty("changes")[2];
        Assert.Equal(
            """{"field":"iban","oldValue":null,"newValue":null,"isValueExcluded":true,"row":null}""",
            excluded.GetRawText());
        Assert.Equal(
            """{"id":"7","action":"changed"}""",
            json.RootElement.GetProperty("changes")[3].GetProperty("row").GetRawText());
    }

    [Fact]
    public void Reads_a_message_from_before_the_origin_and_the_extensions()
    {
        const string message = """
            {"recordId":"0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47","scopeId":"0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48",
             "scopeKey":"audit.accounts.renamed","occurredAt":"2026-12-10T09:00:00+00:00","module":"banking",
             "entityType":"account","entityId":"17","action":"changed"}
            """;

        var record = JsonSerializer.Deserialize<AuditRecordedIntegrationEvent>(
            message,
            JsonSerializerOptions.Web)!.ToAuditRecord();

        Assert.Equal((null, null), (record.Application, record.Channel));
        Assert.Equal(AuditCategory.Change, record.Category);
        Assert.Empty(record.Extensions);
    }

    [Fact]
    public void Names_the_message_type_after_the_publishing_module() =>
        Assert.Equal("banking.audit-recorded.v1", AuditRecordedIntegrationEvent.MessageTypeOf("banking"));

    [Fact]
    public void Rejects_an_unknown_value_kind() =>
        Assert.Throws<FormatException>(() => new AuditWireValue("colour", "red").ToAuditValue());
}
