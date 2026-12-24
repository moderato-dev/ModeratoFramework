using Microsoft.EntityFrameworkCore;

namespace Moderato.Modules.AuthorizationServer;

// OpenIddict's own tables: applications, authorizations, scopes and tokens. Read them through OpenIddict's managers.
internal sealed class AuthorizationServerDbContext(
    DbContextOptions<AuthorizationServerDbContext> options
) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(AuthorizationServerDefaults.Schema);
        modelBuilder.UseOpenIddict<Guid>();
    }
}
