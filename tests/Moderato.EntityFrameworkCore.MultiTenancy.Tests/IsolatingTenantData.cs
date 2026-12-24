using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.MultiTenancy.Tests.Fixtures;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy.Tests;

/// <summary>
/// Tenant column strategy against SQL Server: another tenant's rows do not exist for this scope (404).
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class IsolatingTenantData(
    NotesDatabase database
) : IClassFixture<NotesDatabase>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<NoteRow> AddNoteAsync(
        TenantId tenantId,
        string text,
        long? folderId = null,
        params string[] comments)
    {
        await using var db = database.CreateContext(tenantId);
        var note = new NoteRow { Text = text, FolderId = folderId };
        foreach (var comment in comments)
            note.Comments.Add(new CommentRow { Text = comment });
        db.Notes.Add(note);
        await db.SaveChangesAsync(Cancellation);
        return note;
    }

    private async Task<string?> StoredTenantOfAsync(long noteId)
    {
        await using var connection = new SqlConnection(database.Database.ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new SqlCommand("SELECT TenantId FROM notes.Notes WHERE Id = @id", connection);
        command.Parameters.AddWithValue("@id", noteId);
        return (await command.ExecuteScalarAsync(Cancellation))?.ToString();
    }

    [Fact]
    public async Task Stamps_the_tenant_of_the_scope_on_insert()
    {
        var note = await AddNoteAsync(Tenants.Acme, "Stamped");

        Assert.Equal(TestTenants.Acme, await StoredTenantOfAsync(note.Id));
    }

    [Fact]
    public async Task Hides_the_rows_of_another_tenant()
    {
        var theirs = await AddNoteAsync(Tenants.Globex, "Globex only");
        await using var db = database.CreateContext(Tenants.Acme);

        Assert.Null(await db.Notes.SingleOrDefaultAsync(n => n.Id == theirs.Id, Cancellation));
        Assert.Null(await db.Notes.FindAsync([theirs.Id], Cancellation));
        Assert.Equal(0, await db.Comments.CountAsync(c => c.NoteId == theirs.Id, Cancellation));
    }

    [Fact]
    public async Task Does_not_load_another_tenants_rows_through_Include()
    {
        long folderId;
        await using (var host = database.CreateContext(tenantId: null))
        {
            var folder = new FolderRow { Name = "Shared folder" };
            host.Folders.Add(folder);
            await host.SaveChangesAsync(Cancellation);
            folderId = folder.Id;
        }

        var ours = await AddNoteAsync(Tenants.Acme, "Ours", folderId, "Our comment");
        await AddNoteAsync(Tenants.Globex, "Theirs", folderId, "Their comment");
        await PlantForeignCommentAsync(ours.Id);
        await using var db = database.CreateContext(Tenants.Acme);

        var loaded = await db.Folders.Include(f => f.Notes).ThenInclude(n => n.Comments).SingleAsync(
            f => f.Id == folderId,
            Cancellation);

        var note = Assert.Single(loaded.Notes);
        Assert.Equal("Ours", note.Text);
        Assert.Equal(["Our comment"], note.Comments.Select(c => c.Text));
    }

    /// <summary>Corrupt data: a Globex comment pointing at an Acme note, written past EF Core.</summary>
    private async Task PlantForeignCommentAsync(long noteId)
    {
        await using var connection = new SqlConnection(database.Database.ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new SqlCommand(
            $"INSERT notes.Comments (NoteId, Text, TenantId) VALUES (@noteId, 'Planted', '{TestTenants.Globex}')",
            connection);
        command.Parameters.AddWithValue("@noteId", noteId);
        await command.ExecuteNonQueryAsync(Cancellation);
    }

    [Fact]
    public async Task Reads_the_tenant_of_each_scope_with_one_model()
    {
        var acmeNote = await AddNoteAsync(Tenants.Acme, "Scoped acme");
        var globexNote = await AddNoteAsync(Tenants.Globex, "Scoped globex");
        var services = new ServiceCollection().AddModeratoMultiTenancy();
        services.AddDbContext<NotesDbContext>(
            options => options.UseSqlServer(database.Database.ConnectionString).UseTenantIsolation());
        await using var provider = services.BuildServiceProvider(validateScopes: true);

        async Task<(IReadOnlyList<long> Ids, object Model)> ReadAsync(TenantId tenantId)
        {
            await using var scope = provider.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenantId);
            var db = scope.ServiceProvider.GetRequiredService<NotesDbContext>();
            var ids = await db.Notes.Where(
                n => n.Id == acmeNote.Id || n.Id == globexNote.Id).Select(n => n.Id).ToListAsync(Cancellation);
            return (ids, db.Model);
        }

        var acme = await ReadAsync(Tenants.Acme);
        var globex = await ReadAsync(Tenants.Globex);
        var acmeAgain = await ReadAsync(Tenants.Acme);

        Assert.Equal([acmeNote.Id], acme.Ids);
        Assert.Equal([globexNote.Id], globex.Ids);
        Assert.Equal([acmeNote.Id], acmeAgain.Ids);
        Assert.Same(acme.Model, globex.Model);
    }

    [Fact]
    public async Task Updates_and_deletes_only_rows_of_its_own_tenant()
    {
        var note = await AddNoteAsync(Tenants.Acme, "Draft", folderId: null, "First");
        await using (var db = database.CreateContext(Tenants.Acme))
        {
            var loaded = await db.Notes.Include(n => n.Comments).SingleAsync(n => n.Id == note.Id, Cancellation);
            loaded.Text = "Final";
            db.Comments.Remove(loaded.Comments.Single());
            await db.SaveChangesAsync(Cancellation);
        }

        await using var reader = database.CreateContext(Tenants.Acme);
        var stored = await reader.Notes.Include(n => n.Comments).SingleAsync(n => n.Id == note.Id, Cancellation);
        Assert.Equal("Final", stored.Text);
        Assert.Empty(stored.Comments);
    }

    [Fact]
    public async Task Deletes_in_bulk_only_the_rows_of_its_own_tenant()
    {
        var ours = await AddNoteAsync(Tenants.Acme, "Bulk");
        var theirs = await AddNoteAsync(Tenants.Globex, "Bulk");
        await using var db = database.CreateContext(Tenants.Acme);

        await db.Notes.Where(n => n.Id == ours.Id || n.Id == theirs.Id).ExecuteDeleteAsync(Cancellation);

        Assert.Null(await StoredTenantOfAsync(ours.Id));
        Assert.Equal(TestTenants.Globex, await StoredTenantOfAsync(theirs.Id));
    }

    [Fact]
    public async Task Reads_and_writes_every_tenant_during_host_maintenance()
    {
        var acmeNote = await AddNoteAsync(Tenants.Acme, "Maintained");
        var globexNote = await AddNoteAsync(Tenants.Globex, "Maintained");
        await using var db = database.CreateContext(tenantId: null);
        using var maintenance = db.TenantIsolation.BypassForHostMaintenance("Test: backfill notes of every tenant");

        var notes = await db.Notes.Where(n => n.Id == acmeNote.Id || n.Id == globexNote.Id).ToListAsync(Cancellation);
        foreach (var note in notes)
            note.Text = "Backfilled";
        var added = new NoteRow { Text = "Seeded for globex" };
        db.Notes.Add(added);
        db.Entry(added).Property(TenantOwnership.TenantIdProperty).CurrentValue = Tenants.Globex;
        await db.SaveChangesAsync(Cancellation);

        Assert.Equal(2, notes.Count);
        Assert.Equal(TestTenants.Globex, await StoredTenantOfAsync(added.Id));
        await using var acme = database.CreateContext(Tenants.Acme);
        Assert.Equal("Backfilled", (await acme.Notes.SingleAsync(n => n.Id == acmeNote.Id, Cancellation)).Text);
    }
}
