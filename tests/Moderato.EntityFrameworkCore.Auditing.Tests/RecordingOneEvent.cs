using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.EntityFrameworkCore.Auditing.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Auditing.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RecordingOneEvent(
    BankingDatabase database
) : IClassFixture<BankingDatabase>,
    IAsyncLifetime
{
    private readonly ServiceProvider _services = database.CreateServices(
        new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero)));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.Database.ResetAsync(cancellationToken: Token);

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    [Fact]
    public async Task Is_saved_with_the_changes_of_the_module()
    {
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();

        Recorder(scope).Record(
            "audit.statements.exported",
            new Dictionary<string, AuditValue> { ["pages"] = 3 },
            subject: new AuditSubject("customer", "17"));
        Assert.Empty(await database.ReadAuditTrailAsync());
        await db.SaveChangesAsync(Token);

        var record = Assert.Single(await database.ReadAuditTrailAsync());
        Assert.Equal(
            ("audit.statements.exported", "custom", "recorded", "customer", "17", "user-1"),
            (record.ScopeKey, record.Category, record.Action, record.EntityType, record.EntityId, record.UserId));
        Assert.Equal("3", record.ScopeParameters["pages"].Value);
    }

    [Fact]
    public async Task Can_be_saved_on_its_own_and_leaves_the_pending_changes_of_the_module_alone()
    {
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        db.Notes.Add(new NoteRow { Id = Guid.CreateVersion7(), Text = "pending" });

        await Recorder(scope).RecordAndSaveAsync(
            "audit.statements.exported",
            category: AuditCategory.Read,
            cancellationToken: Token);

        var record = Assert.Single(await database.ReadAuditTrailAsync());
        Assert.Equal(
            ("read", "read", (string?)null, "user-1", Guid.Parse(TestTenants.Acme)),
            (record.Category, record.Action, record.EntityType, record.UserId, record.TenantId));
        Assert.True(db.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task Stores_a_read_as_one_record_of_the_current_scope_in_its_own_transaction()
    {
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        db.Notes.Add(new NoteRow { Id = Guid.CreateVersion7(), Text = "pending" });
        using var audit = scope.ServiceProvider.GetRequiredService<IAuditScopeFactory>()
            .Begin("audit.notes.viewed", category: AuditCategory.Read);
        audit.Extend("shownIds", "7");

        await Recorder(scope).RecordCurrentScopeAndSaveAsync("note", "7", Token);

        var record = Assert.Single(await database.ReadAuditTrailAsync());
        Assert.Equal(
            ("audit.notes.viewed", "read", "read", "note", "7", "user-1"),
            (record.ScopeKey, record.Category, record.Action, record.EntityType, record.EntityId, record.UserId));
        Assert.True(db.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task Refuses_to_store_a_read_outside_a_scope()
    {
        await using var scope = OpenScope();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Recorder(scope).RecordCurrentScopeAndSaveAsync("note", null, Token));
    }

    [Fact]
    public async Task A_change_made_while_reading_is_a_change()
    {
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        using var audit = scope.ServiceProvider.GetRequiredService<IAuditScopeFactory>()
            .Begin("audit.notes.viewed", category: AuditCategory.Read);
        db.Notes.Add(new NoteRow { Id = Guid.CreateVersion7(), Text = "viewed" });

        await db.SaveChangesAsync(Token);

        Assert.Equal("change", Assert.Single(await database.ReadAuditTrailAsync()).Category);
    }

    // The link Moderato.AspNetCore.Mcp documents between a tool call and what it changed.
    [Fact]
    public async Task Is_found_from_the_changes_through_the_scope_both_are_made_in()
    {
        await using var scope = OpenScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        var scopes = scope.ServiceProvider.GetRequiredService<IAuditScopeFactory>();

        using var call = scopes.Begin("audit.mcp.tool-called");
        await Recorder(scope).RecordAndSaveAsync("audit.mcp.tool-called", cancellationToken: Token);
        db.Notes.Add(new NoteRow { Id = Guid.CreateVersion7(), Text = "without a scope" });
        await db.SaveChangesAsync(Token);
        using (scopes.Begin("audit.notes.written"))
        {
            db.Notes.Add(new NoteRow { Id = Guid.CreateVersion7(), Text = "in a scope of the handler" });
            await db.SaveChangesAsync(Token);
        }

        var trail = await database.ReadAuditTrailAsync();
        var recorded = Assert.Single(trail, record => record.Action == "recorded");
        var direct = Assert.Single(trail, record =>
            record.Action != "recorded" && record.ScopeKey == "audit.mcp.tool-called");
        var nested = Assert.Single(trail, record => record.ScopeKey == "audit.notes.written");
        Assert.NotNull(recorded.ParentScopeId);
        Assert.Equal(recorded.ParentScopeId, direct.ScopeId);
        Assert.Equal(recorded.ParentScopeId, nested.ParentScopeId);
        Assert.DoesNotContain(trail, record => record.ParentScopeId == recorded.ScopeId);
    }

    private static IAuditRecorder Recorder(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredKeyedService<IAuditRecorder>("banking");

    private AsyncServiceScope OpenScope()
    {
        var scope = _services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("user-1");
        return scope;
    }
}
