using Microsoft.EntityFrameworkCore;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy.Tests.Fixtures;

/// <summary>
/// A module's DbContext with tenant-owned rows (notes, comments) and a global one (folders). It gets the scope's
/// <see cref="ITenantContext"/> from DI and exposes it to the query filter through <see cref="TenantIsolation"/>.
/// </summary>
public sealed class NotesDbContext(
    DbContextOptions<NotesDbContext> options,
    ITenantContext tenantContext
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    public DbSet<FolderRow> Folders => Set<FolderRow>();

    public DbSet<NoteRow> Notes => Set<NoteRow>();

    public DbSet<CommentRow> Comments => Set<CommentRow>();

    public static NotesDbContext Create(
        TenantId? tenantId,
        string connectionString = "Server=unused;Database=unused") =>
        new(Options(connectionString), new FixedTenantContext(tenantId));

    public static DbContextOptions<NotesDbContext> Options(string connectionString) =>
        new DbContextOptionsBuilder<NotesDbContext>().UseSqlServer(connectionString).UseTenantIsolation().Options;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("notes");
        modelBuilder.Entity<FolderRow>(folder =>
        {
            folder.ToTable("Folders");
            folder.HasMany(f => f.Notes).WithOne().HasForeignKey(n => n.FolderId);
        });
        modelBuilder.Entity<NoteRow>(note =>
        {
            note.ToTable("Notes");
            note.IsTenantOwned();
            note.HasMany(n => n.Comments).WithOne().HasForeignKey(c => c.NoteId);
        });
        modelBuilder.Entity<CommentRow>(comment =>
        {
            comment.ToTable("Comments");
            comment.IsTenantOwned();
        });
    }
}

/// <summary>Global: not tenant-owned.</summary>
public sealed class FolderRow
{
    public long Id { get; set; }

    public required string Name { get; set; }

    public ICollection<NoteRow> Notes { get; } = [];
}

public sealed class NoteRow
{
    public long Id { get; set; }

    public long? FolderId { get; set; }

    public required string Text { get; set; }

    public ICollection<CommentRow> Comments { get; } = [];
}

public sealed class CommentRow
{
    public long Id { get; set; }

    public long NoteId { get; set; }

    public required string Text { get; set; }
}
