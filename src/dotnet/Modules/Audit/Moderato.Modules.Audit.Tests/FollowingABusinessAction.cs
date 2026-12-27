using System.Net;
using Moderato.Auditing.Primitives;
using Moderato.Messaging;
using Moderato.Modules.Audit.Contracts.Responses;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class FollowingABusinessAction(
    AuditDatabase database
) : IClassFixture<AuditDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_tree_holds_the_action_and_all_that_followed_wherever_you_start()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var (order, handler, job) = (NewScope(app), NewScope(app), NewScope(app));
        await StoreAsync(app, Records.Note(app.Time, entityId: "order", scopeId: order));
        await StoreAsync(app, After(order, Records.Note(app.Time, entityId: "handler", scopeId: handler)));
        await StoreAsync(app, After(handler, Records.Note(app.Time, entityId: "job", scopeId: job)));
        await StoreAsync(app, Records.Note(app.Time, entityId: "other"));

        var fromTheTop = await GetTreeAsync(app, order, AuditApp.ReadChanges);
        var fromTheJob = await GetTreeAsync(app, job, AuditApp.ReadChanges);

        Assert.Equal(["order", "handler", "job"], fromTheTop.Records.Select(r => r.EntityId));
        Assert.Equal(["order", "handler", "job"], fromTheJob.Records.Select(r => r.EntityId));
        Assert.Equal(order, fromTheJob.RootScopeId);
        Assert.False(fromTheJob.IsTruncated);
    }

    [Fact]
    public async Task An_action_without_a_change_of_its_own_still_holds_its_followers_together()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var (unrecorded, first, second) = (NewScope(app), NewScope(app), NewScope(app));
        await StoreAsync(app, After(unrecorded, Records.Note(app.Time, entityId: "first", scopeId: first)));
        await StoreAsync(app, After(unrecorded, Records.Note(app.Time, entityId: "second", scopeId: second)));

        var tree = await GetTreeAsync(app, second, AuditApp.ReadChanges);

        Assert.Equal(["first", "second"], tree.Records.Select(r => r.EntityId));
    }

    [Fact]
    public async Task Records_without_the_right_are_left_out_and_what_followed_from_them_stays()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var (order, invoice, note) = (NewScope(app), NewScope(app), NewScope(app));
        await StoreAsync(app, Records.Note(app.Time, entityId: "order", scopeId: order));
        await StoreAsync(
            app,
            After(order, Records.Note(app.Time, entityId: "invoice", scopeId: invoice, module: "invoices")));
        await StoreAsync(app, After(invoice, Records.Note(app.Time, entityId: "note", scopeId: note)));

        var tree = await GetTreeAsync(app, order, AuditApp.ReadChanges);

        Assert.Equal(["order", "note"], tree.Records.Select(r => r.EntityId));
    }

    [Fact]
    public async Task An_action_outside_the_cut_of_a_large_tree_is_still_there_when_you_open_it()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var import = NewScope(app);
        var rows = Enumerable.Range(0, 201).Select(_ => NewScope(app)).ToList();
        await StoreAsync(app, Records.Note(app.Time, entityId: "import", scopeId: import));
        foreach (var row in rows)
            await StoreAsync(app, After(import, Records.Note(app.Time, entityId: "row", scopeId: row)));

        var fromTheTop = await GetTreeAsync(app, import, AuditApp.ReadChanges);
        var outside = rows.Except(fromTheTop.Records.Select(r => r.ScopeId)).First();
        var fromOutside = await GetTreeAsync(app, outside, AuditApp.ReadChanges);

        Assert.True(fromOutside.IsTruncated);
        Assert.Equal(import, fromOutside.RootScopeId);
        Assert.Contains(fromOutside.Records, r => r.ScopeId == outside);
        Assert.Contains(fromOutside.Records, r => r.ScopeId == import);
    }

    [Fact]
    public async Task An_action_after_more_records_than_the_tree_returns_is_still_there_when_you_open_it()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var (import, followUp) = (NewScope(app), NewScope(app));
        for (var i = 0; i < 500; i++)
            await StoreAsync(app, Records.Note(app.Time, entityId: "row", scopeId: import));
        await StoreAsync(app, After(import, Records.Note(app.Time, entityId: "follow-up", scopeId: followUp)));

        var tree = await GetTreeAsync(app, followUp, AuditApp.ReadChanges);

        Assert.True(tree.IsTruncated);
        Assert.Equal("follow-up", tree.Records[^1].EntityId);
    }

    [Fact]
    public async Task Another_tenant_finds_nothing()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var scope = NewScope(app);
        await StoreAsync(app, Records.Note(app.Time, scopeId: scope));

        var tree = await GetTreeAsync(app, scope, AuditApp.ReadChanges, TestTenants.Globex);

        Assert.Empty(tree.Records);
    }

    [Fact]
    public async Task Without_any_right_the_answer_is_403()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient(TestTenants.Acme, "auditor-1", "notes.notes.read");

        using var response = await client.GetAsync(Tree(NewScope(app)), Token);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden);
    }

    private static Uri Tree(Guid scopeId) => new($"/api/moderato/audit/scopes/{scopeId}/tree", UriKind.Relative);

    private static Guid NewScope(AuditApp app) => Guid.CreateVersion7(app.Time.GetUtcNow());

    private static AuditRecordedIntegrationEvent After(Guid parentScopeId, AuditRecordedIntegrationEvent record) =>
        record with { ParentScopeId = parentScopeId };

    private static async Task StoreAsync(AuditApp app, AuditRecordedIntegrationEvent record)
    {
        var delivered = await app.DeliverAsync(record, record.TenantId?.ToString(), publisher: record.Module);
        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
    }

    private static async Task<AuditScopeTree> GetTreeAsync(
        AuditApp app,
        Guid scopeId,
        string permission,
        string tenantId = TestTenants.Acme)
    {
        using var client = app.CreateClient(tenantId, "auditor-1", permission);
        return (await client.GetFromJsonAsync<AuditScopeTree>(Tree(scopeId), Token))!;
    }
}
