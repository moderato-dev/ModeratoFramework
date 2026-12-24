using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;

namespace Moderato.Modules.Identity;

// ADR-0036: no Identity roles, roles come from the app's one role source. Login keys fit a SQL Server index key.
internal class IdentityModuleDbContext : IdentityUserContext<IdentityModuleUser, Guid>
{
    private const string Unbounded = "nvarchar(max)";

    public IdentityModuleDbContext(DbContextOptions<IdentityModuleDbContext> options)
        : base(options)
    {
    }

    protected IdentityModuleDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<AppUserRoleRow> AppUserRoles => Set<AppUserRoleRow>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(IdentityModuleTables.Schema);
        builder.ApplyModeratoOutbox();
        // The sizes of the frozen migration, where they differ from the default length.
        builder.Entity<IdentityModuleUser>(user =>
        {
            user.Property(u => u.PasswordHash).HasColumnType(Unbounded);
            user.Property(u => u.SecurityStamp).HasColumnType(Unbounded);
            user.Property(u => u.ConcurrencyStamp).HasColumnType(Unbounded);
            user.Property(u => u.PhoneNumber).HasColumnType(Unbounded);
        });
        builder.Entity<IdentityUserClaim<Guid>>(claim =>
        {
            claim.Property(c => c.ClaimType).HasColumnType(Unbounded);
            claim.Property(c => c.ClaimValue).HasColumnType(Unbounded);
        });
        builder.Entity<IdentityUserLogin<Guid>>(login =>
        {
            login.Property(l => l.ProviderDisplayName).HasColumnType(Unbounded);
            login.Property(l => l.LoginProvider)
                .HasMaxLength(IdentityModuleTables.LoginProviderMaxLength)
                .UseCollation(IdentityModuleTables.KeyCollation);
            login.Property(l => l.ProviderKey)
                .HasMaxLength(IdentityModuleTables.ProviderKeyMaxLength)
                .UseCollation(IdentityModuleTables.KeyCollation);
        });
        builder.Entity<IdentityUserToken<Guid>>(token =>
        {
            token.Property(t => t.Value).HasColumnType(Unbounded);
            token.Property(t => t.LoginProvider).HasMaxLength(IdentityModuleTables.LoginProviderMaxLength);
            token.Property(t => t.Name).HasMaxLength(IdentityModuleTables.LoginProviderMaxLength);
        });
        builder.Entity<AppUserRoleRow>(role =>
        {
            role.ToTable(IdentityModuleTables.RolesTableName);
            role.HasKey(r => new { r.UserId, r.Role });
            role.Property(r => r.Role)
                .HasMaxLength(StringLengths.Default)
                .UseCollation(IdentityModuleTables.KeyCollation);
            role.HasOne<IdentityModuleUser>().WithMany().HasForeignKey(r => r.UserId);
        });
    }
}
