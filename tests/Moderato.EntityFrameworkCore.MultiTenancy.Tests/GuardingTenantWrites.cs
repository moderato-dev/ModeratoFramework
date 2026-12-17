using Moderato.EntityFrameworkCore.MultiTenancy.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.MultiTenancy.Tests;

/// <summary>
/// The save interceptor refuses writes that would cross tenants: a bug, not a business error, so an exception before
/// anything reaches the database. The allowed writes are in <see cref="IsolatingTenantData"/>.
/// </summary>
public sealed class GuardingTenantWrites
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Refuses_to_insert_a_tenant_owned_row_in_host_scope()
    {
        await using var db = NotesDbContext.Create(tenantId: null);
        db.Notes.Add(new NoteRow { Text = "Orphan" });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));

        Assert.Contains("host scope", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_the_synchronous_save_too()
    {
        using var db = NotesDbContext.Create(tenantId: null);
        db.Notes.Add(new NoteRow { Text = "Orphan" });

        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task Refuses_to_insert_a_row_for_another_tenant()
    {
        await using var db = NotesDbContext.Create(Tenants.Acme);
        var note = new NoteRow { Text = "Planted" };
        db.Notes.Add(note);
        db.Entry(note).Property(TenantOwnership.TenantIdProperty).CurrentValue = Tenants.Globex;

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task Refuses_to_update_a_row_of_another_tenant()
    {
        await using var db = NotesDbContext.Create(Tenants.Acme);
        var note = new NoteRow { Id = 1, Text = "Theirs" };
        db.Attach(note);
        db.Entry(note).Property(TenantOwnership.TenantIdProperty).OriginalValue = Tenants.Globex;
        db.Entry(note).Property(TenantOwnership.TenantIdProperty).CurrentValue = Tenants.Globex;
        note.Text = "Mine now";

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task Refuses_to_update_a_row_whose_tenant_is_unknown()
    {
        await using var db = NotesDbContext.Create(Tenants.Acme);
        db.Update(new NoteRow { Id = 1, Text = "Attached, never loaded" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task Refuses_to_delete_a_row_of_another_tenant()
    {
        await using var db = NotesDbContext.Create(Tenants.Acme);
        var note = new NoteRow { Id = 1, Text = "Theirs" };
        db.Attach(note);
        db.Entry(note).Property(TenantOwnership.TenantIdProperty).OriginalValue = Tenants.Globex;
        db.Remove(note);

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task Refuses_to_move_a_row_to_another_tenant()
    {
        await using var db = NotesDbContext.Create(Tenants.Acme);
        var note = new NoteRow { Id = 1, Text = "Mine" };
        db.Attach(note);
        db.Entry(note).Property(TenantOwnership.TenantIdProperty).OriginalValue = Tenants.Acme;
        db.Entry(note).Property(TenantOwnership.TenantIdProperty).CurrentValue = Tenants.Globex;

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task Refuses_an_insert_without_an_explicit_tenant_during_host_maintenance()
    {
        await using var db = NotesDbContext.Create(tenantId: null);
        using var maintenance = db.TenantIsolation.BypassForHostMaintenance("Test: seed without tenant");
        db.Notes.Add(new NoteRow { Text = "Whose?" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));
    }
}
