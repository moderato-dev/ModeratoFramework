using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Auditing.EntityFrameworkCore.Tests.Fixtures;
using Moderato.Auditing.Primitives;
using Moderato.Context;

namespace Moderato.Auditing.EntityFrameworkCore.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class StampingAuditColumns(
    BankingDatabase database
) : IClassFixture<BankingDatabase>,
    IAsyncDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Now);
    private ServiceProvider? _services;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
            await _services.DisposeAsync();
    }

    [Fact]
    public async Task Stamps_who_created_and_changed_a_row_and_when()
    {
        _services = database.CreateServices(_time);
        var id = Guid.CreateVersion7(Now);
        await SaveAsync("user-1", db => db.Notes.Add(new NoteRow { Id = id, Text = "First" }));
        _time.Advance(TimeSpan.FromHours(1));

        await SaveAsync("user-2", db => db.Notes.Single(n => n.Id == id).Text = "Second");

        Assert.Equal((Now, "user-1", Now.AddHours(1), "user-2"), await ReadColumnsAsync("Notes", id));
    }

    [Fact]
    public async Task Stamps_rows_whose_entity_type_is_not_audited_too()
    {
        _services = database.CreateServices(_time, customerLevel: AuditLevel.Off);
        var id = Guid.CreateVersion7(Now);

        await SaveAsync("user-3", db => db.Drafts.Add(new DraftRow { Id = id, Text = "Draft" }));

        Assert.Equal((Now, "user-3", Now, "user-3"), await ReadColumnsAsync("Drafts", id));
    }

    [Fact]
    public async Task Stamps_the_system_actor_when_no_user_did_it()
    {
        _services = database.CreateServices(_time);
        var id = Guid.CreateVersion7(Now);
        await using (var scope = _services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().RunAsSystem(
                SystemActors.Job("nightly-import"));
            var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
            db.Notes.Add(new NoteRow { Id = id, Text = "Imported" });
            await db.SaveChangesAsync(Token);
        }

        Assert.Equal(
            (Now, "system:job:nightly-import", Now, "system:job:nightly-import"),
            await ReadColumnsAsync("Notes", id));
    }

    [Fact]
    public async Task Keeps_the_creator_when_the_caller_overwrites_it()
    {
        _services = database.CreateServices(_time);
        var id = Guid.CreateVersion7(Now);
        await SaveAsync("user-1", db => db.Notes.Add(new NoteRow { Id = id, Text = "First" }));

        await SaveAsync("user-2", db =>
        {
            var note = db.Notes.Single(n => n.Id == id);
            note.Text = "Second";
            db.Entry(note).Property(AuditColumns.CreatedBy).CurrentValue = "someone-else";
        });

        Assert.Equal("user-1", (await ReadColumnsAsync("Notes", id)).CreatedBy);
    }

    [Fact]
    public async Task Leaves_the_user_empty_for_system_work()
    {
        _services = database.CreateServices(_time);
        var id = Guid.CreateVersion7(Now);

        await SaveAsync(userId: null, db => db.Notes.Add(new NoteRow { Id = id, Text = "By a job" }));

        Assert.Null((await ReadColumnsAsync("Notes", id)).CreatedBy);
    }

    private async Task SaveAsync(string? userId, Action<BankingDbContext> change)
    {
        await using var scope = _services!.CreateAsyncScope();
        if (userId is not null)
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(userId);
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        change(db);
        await db.SaveChangesAsync(Token);
    }

    private async Task<(DateTimeOffset CreatedAt, string? CreatedBy, DateTimeOffset ChangedAt, string? ChangedBy)>
        ReadColumnsAsync(
        string table,
        Guid id)
    {
        await using var scope = _services!.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        var query = table == "Notes"
            ? db.Database.SqlQuery<AuditColumnValues>(
                $"SELECT CreatedAt, CreatedBy, ChangedAt, ChangedBy FROM banking.Notes WHERE Id = {id}")
            : db.Database.SqlQuery<AuditColumnValues>(
                $"SELECT CreatedAt, CreatedBy, ChangedAt, ChangedBy FROM banking.Drafts WHERE Id = {id}");
        var row = await query.SingleAsync(Token);
        return (row.CreatedAt, row.CreatedBy, row.ChangedAt, row.ChangedBy);
    }
}

/// <summary>The audit columns of one row, read with plain SQL.</summary>
public sealed record AuditColumnValues(
    DateTimeOffset CreatedAt,
    string? CreatedBy,
    DateTimeOffset ChangedAt,
    string? ChangedBy
);
