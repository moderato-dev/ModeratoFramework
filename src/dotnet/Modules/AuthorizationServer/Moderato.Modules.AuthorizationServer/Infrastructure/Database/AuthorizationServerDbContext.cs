using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.AuthorizationServer;

namespace Moderato.Modules.AuthorizationServer.Infrastructure.Database;

// OpenIddict's own tables: applications, authorizations, scopes and tokens (read them through OpenIddict's managers),
// the personal keys, and the outbox for the notifications.
internal sealed class AuthorizationServerDbContext(
    DbContextOptions<AuthorizationServerDbContext> options
) : DbContext(options)
{
    public DbSet<PersonalKeyRow> PersonalKeys => Set<PersonalKeyRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(AuthorizationServerDefaults.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.UseOpenIddict<Guid>();
        modelBuilder.Entity<PersonalKeyRow>(key =>
        {
            key.ToTable("PersonalKeys");
            key.HasKey(row => row.Id);
            key.Property(row => row.UserId).HasMaxLength(PersonalKeyRow.UserIdMaxLength);
            key.Property(row => row.Scheme).HasMaxLength(PersonalKeyRow.SchemeMaxLength);
            key.Property(row => row.Name).HasMaxLength(PersonalKeyRow.NameMaxLength);
            key.Property(row => row.Prefix).HasMaxLength(PersonalKeyRow.PrefixMaxLength);
            key.Property(row => row.SecretHash).HasMaxLength(PersonalKeyRow.HashLength).IsFixedLength();
            key.HasIndex(row => row.UserId);
        });
    }
}
