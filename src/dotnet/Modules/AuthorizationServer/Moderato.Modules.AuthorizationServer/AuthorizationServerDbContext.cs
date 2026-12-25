using Microsoft.EntityFrameworkCore;

namespace Moderato.Modules.AuthorizationServer;

// OpenIddict's own tables: applications, authorizations, scopes and tokens (read them through OpenIddict's managers),
// and the personal keys.
internal sealed class AuthorizationServerDbContext(
    DbContextOptions<AuthorizationServerDbContext> options
) : DbContext(options)
{
    public DbSet<PersonalKeyRow> PersonalKeys => Set<PersonalKeyRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(AuthorizationServerDefaults.Schema);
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
