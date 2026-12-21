using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Audit.Tests.Fixtures;

/// <summary>Storage row of a note: identity key, tenant-owned, audit columns.</summary>
public sealed class NoteRow
{
    public long Id { get; set; }

    public string Text { get; set; } = string.Empty;
}

/// <summary>The audited sample module's DbContext: schema <c>notes</c>, its own outbox, tenant isolation.</summary>
public sealed class NotesDbContext(
    DbContextOptions<NotesDbContext> options,
    ITenantContext tenantContext
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public DbSet<NoteRow> Notes => Set<NoteRow>();

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(NotesModule.ModuleName);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<NoteRow>(note =>
        {
            note.ToTable("Notes");
            note.Property(n => n.Text).HasMaxLength(200);
            note.IsTenantOwned();
            note.HasAuditColumns();
        });
    }
}

/// <summary>A business module as an application writes it: EF Core, tenant isolation, outbox, auditing.</summary>
public sealed class NotesModule : IModule
{
    public const string ModuleName = "notes";

    public const string ConnectionStringName = "app";

    public const string CreateScript = """
        CREATE TABLE notes.Notes (
            Id bigint IDENTITY NOT NULL PRIMARY KEY, Text nvarchar(200) NOT NULL, TenantId varchar(63) NOT NULL,
            CreatedAt datetimeoffset NOT NULL, CreatedBy nvarchar(128) NULL, ChangedAt datetimeoffset NOT NULL, ChangedBy nvarchar(128) NULL);
        """;

    public string Name => ModuleName;

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        services.AddDbContext<NotesDbContext>(options => options.UseSqlServer(connectionString).UseTenantIsolation());
        services.AddAuditPolicy(ModuleName, AuditLevel.Full);
        services.AddMessaging(ModuleName, m => m
            .UseEntityFrameworkOutbox<NotesDbContext>()
            .UseEntityFrameworkAuditing<NotesDbContext>(audit => audit.Entity<NoteRow>("note", note => note.Id)));
    }
}
