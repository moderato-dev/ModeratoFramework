using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.Messaging;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts.Queries;
using Moderato.Modules.Audit.Contracts.Responses;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SearchingAuditRecords(
    AuditDatabase database
) : IClassFixture<AuditDatabase>,
    IAsyncLifetime
{
    private static readonly Uri AuditRecords = new("/api/moderato/audit/records", UriKind.Relative);

    private AuditApp _app = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _app = await AuditApp.StartAsync(database.ConnectionString);

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Returns_the_records_of_the_callers_tenant_only()
    {
        var scope = NewScope();
        var acme = await StoreAsync(Records.Note(_app.Time, tenantId: TestTenants.Acme, scopeId: scope));
        await StoreAsync(
            Records.Note(_app.Time, tenantId: TestTenants.Globex, scopeId: scope),
            tenantId: TestTenants.Globex);

        var page = await SearchAsync(TestTenants.Acme, new AuditRecordsQuery { ScopeId = scope });

        Assert.Equal([acme.RecordId], page.Items.Select(r => r.RecordId));
    }

    [Fact]
    public async Task Finds_the_history_of_one_object()
    {
        var created = await StoreAsync(Records.Note(_app.Time, entityId: "history-1"));
        var changed = await StoreAsync(Records.Note(_app.Time, entityId: "history-1", action: "changed"));
        await StoreAsync(Records.Note(_app.Time, entityId: "history-2"));

        var page = await SearchAsync(
            TestTenants.Acme,
            new AuditRecordsQuery { Module = "notes", EntityType = "note", EntityId = "history-1" });

        Assert.Equal([changed.RecordId, created.RecordId], page.Items.Select(r => r.RecordId));
    }

    [Fact]
    public async Task Finds_what_one_user_did()
    {
        var scope = NewScope();
        var mine = await StoreAsync(Records.Note(_app.Time, userId: "user-7", scopeId: scope));
        await StoreAsync(Records.Note(_app.Time, userId: "user-8", scopeId: scope));

        var page = await SearchAsync(TestTenants.Acme, new AuditRecordsQuery { ScopeId = scope, UserId = "user-7" });

        Assert.Equal([mine.RecordId], page.Items.Select(r => r.RecordId));
    }

    [Fact]
    public async Task Finds_the_records_of_one_business_action()
    {
        var scope = NewScope();
        var first = await StoreAsync(Records.Note(_app.Time, scopeId: scope, entityId: "a"));
        var second = await StoreAsync(Records.Note(_app.Time, scopeId: scope, entityId: "b"));
        await StoreAsync(Records.Note(_app.Time));

        var page = await SearchAsync(TestTenants.Acme, new AuditRecordsQuery { ScopeId = scope });

        Assert.Equal([second.RecordId, first.RecordId], page.Items.Select(r => r.RecordId));
    }

    [Fact]
    public async Task Finds_the_records_of_one_trace()
    {
        const string trace = "4bf92f3577b34da6a3ce929d0e0e4736";
        var traced = await StoreAsync(Records.Note(_app.Time, traceId: trace));
        await StoreAsync(Records.Note(_app.Time, traceId: "00000000000000000000000000000001"));

        var page = await SearchAsync(TestTenants.Acme, new AuditRecordsQuery { TraceId = trace });

        Assert.Equal([traced.RecordId], page.Items.Select(r => r.RecordId));
    }

    [Fact]
    public async Task Finds_a_time_range_from_inclusive_before_exclusive()
    {
        var scope = NewScope();
        var start = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        await StoreAsync(Records.Note(_app.Time, scopeId: scope, occurredAt: start.AddTicks(-1)));
        var atStart = await StoreAsync(Records.Note(_app.Time, scopeId: scope, occurredAt: start));
        var inside = await StoreAsync(Records.Note(_app.Time, scopeId: scope, occurredAt: start.AddHours(23)));
        await StoreAsync(Records.Note(_app.Time, scopeId: scope, occurredAt: start.AddDays(1)));

        var page = await SearchAsync(
            TestTenants.Acme,
            new AuditRecordsQuery { ScopeId = scope, OccurredFrom = start, OccurredBefore = start.AddDays(1) });

        Assert.Equal([inside.RecordId, atStart.RecordId], page.Items.Select(r => r.RecordId));
    }

    [Fact]
    public async Task Finds_one_kind_of_action()
    {
        var scope = NewScope();
        await StoreAsync(Records.Note(_app.Time, scopeId: scope, action: "created"));
        var deleted = await StoreAsync(Records.Note(_app.Time, scopeId: scope, action: "deleted"));

        var page = await SearchAsync(TestTenants.Acme, new AuditRecordsQuery { ScopeId = scope, Action = "deleted" });

        Assert.Equal([deleted.RecordId], page.Items.Select(r => r.RecordId));
    }

    [Fact]
    public async Task Pages_newest_first_and_keeps_the_store_order_for_equal_times()
    {
        var scope = NewScope();
        var at = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var oldest = await StoreAsync(Records.Note(_app.Time, scopeId: scope, occurredAt: at.AddMinutes(-1)));
        var storedFirst = await StoreAsync(Records.Note(_app.Time, scopeId: scope, occurredAt: at));
        var storedSecond = await StoreAsync(Records.Note(_app.Time, scopeId: scope, occurredAt: at));

        var first = await SearchAsync(TestTenants.Acme, new AuditRecordsQuery { ScopeId = scope, PageSize = 2 });
        var second = await SearchAsync(
            TestTenants.Acme,
            new AuditRecordsQuery { ScopeId = scope, PageSize = 2, Page = 2 });

        Assert.Equal([storedSecond.RecordId, storedFirst.RecordId], first.Items.Select(r => r.RecordId));
        Assert.Equal([oldest.RecordId], second.Items.Select(r => r.RecordId));
        Assert.Equal((3L, 2), (first.TotalItems, first.TotalPages));
    }

    [Fact]
    public async Task Returns_keys_and_typed_values_never_translated_text()
    {
        var record = await StoreAsync(Records.Note(_app.Time, entityId: "typed-1"));
        using var client = _app.CreateAuditor(TestTenants.Acme);

        using var response = await client.QueryAsJsonAsync(
            AuditRecords,
            new AuditRecordsQuery { EntityId = "typed-1" },
            Token);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        var item = Assert.Single(json.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(record.RecordId, item.GetProperty("recordId").GetGuid());
        Assert.Equal("audit.notes.written", item.GetProperty("scopeKey").GetString());
        Assert.Equal(
            """{"kind":"wholeNumber","value":"3"}""",
            item.GetProperty("scopeParameters").GetProperty("noteCount").GetRawText());
        Assert.Equal(
            """{"field":"text","oldValue":null,"newValue":{"kind":"text","value":"Hello"},"""
                + "\"isValueExcluded\":false,\"row\":null}",
            item.GetProperty("changes")[0].GetRawText());
        Assert.Equal(
            ("user-42", "notes", "note", "created"),
            (
                item.GetProperty("userId").GetString(),
                item.GetProperty("module").GetString(),
                item.GetProperty("entityType").GetString(),
                item.GetProperty("action").GetString()));
    }

    [Fact]
    public async Task Rejects_a_page_larger_than_the_maximum()
    {
        using var client = _app.CreateAuditor(TestTenants.Acme);

        using var response = await client.QueryAsJsonAsync(
            AuditRecords,
            new AuditRecordsQuery { PageSize = PageRequest.MaxPageSize + 1 },
            Token);

        await response.AssertValidationProblemAsync(nameof(PageRequest.PageSize));
    }

    [Fact]
    public async Task In_host_scope_only_records_without_a_tenant_are_found()
    {
        var scope = NewScope();
        var host = await StoreAsync(Records.Note(_app.Time, tenantId: null, scopeId: scope), tenantId: null);
        await StoreAsync(Records.Note(_app.Time, tenantId: TestTenants.Acme, scopeId: scope));
        await using var hostScope = _app.Services.CreateAsyncScope();

        var page = await hostScope.ServiceProvider.GetRequiredService<IAuditRecordReadStore>().SearchAsync(
            new AuditRecordsQuery { ScopeId = scope },
            new AuditRights(AuditRights.All(["notes"])),
            Token);

        Assert.Equal([host.RecordId], page.Items.Select(r => r.RecordId));
    }

    private Guid NewScope() => Guid.CreateVersion7(_app.Time.GetUtcNow());

    private async Task<AuditRecordedIntegrationEvent> StoreAsync(
        AuditRecordedIntegrationEvent record,
        string? tenantId = TestTenants.Acme)
    {
        var delivered = await _app.DeliverAsync(record, tenantId);
        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        return record;
    }

    private async Task<PagedResult<AuditRecordItem>> SearchAsync(string tenantId, AuditRecordsQuery query)
    {
        using var client = _app.CreateAuditor(tenantId);
        using var response = await client.QueryAsJsonAsync(AuditRecords, query, Token);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadPageAsync<AuditRecordItem>(Token);
    }
}
