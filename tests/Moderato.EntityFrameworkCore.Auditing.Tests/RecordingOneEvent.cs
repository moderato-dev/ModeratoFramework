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

    private static IAuditRecorder Recorder(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredKeyedService<IAuditRecorder>("banking");

    private AsyncServiceScope OpenScope()
    {
        var scope = _services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("user-1");
        return scope;
    }
}
