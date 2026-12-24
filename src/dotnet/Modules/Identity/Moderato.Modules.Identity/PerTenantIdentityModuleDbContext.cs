using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Identity;

// ADR-0062: the tenant stands next to the user, its logins and its roles, never inside an id or a key they carry.
// Without a tenant (host scope): the users of the platform.
internal sealed class PerTenantIdentityModuleDbContext(
    DbContextOptions<PerTenantIdentityModuleDbContext> options,
    ITenantContext tenant
) : IdentityModuleDbContext(options)
{
    private Guid? CurrentTenantId => tenant.TenantId?.Value;

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampTenant();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        StampTenant();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        const string tenantId = IdentityModuleTables.TenantIdColumn;
        builder.Entity<IdentityModuleUser>(user =>
        {
            IsInTenant(user);
            user.Metadata.RemoveIndex(user.Metadata.GetIndexes().Single(index => index.IsUnique));
            user.HasIndex(tenantId, nameof(IdentityModuleUser.NormalizedUserName))
                .HasDatabaseName("UserNameIndex")
                .IsUnique()
                .HasFilter("[NormalizedUserName] IS NOT NULL");
        });
        builder.Entity<IdentityUserLogin<Guid>>(login =>
        {
            IsInTenant(login);
            login.HasKey(l => new { l.LoginProvider, l.ProviderKey, l.UserId });
            login.HasIndex(
                    tenantId,
                    nameof(IdentityUserLogin<Guid>.LoginProvider),
                    nameof(IdentityUserLogin<Guid>.ProviderKey))
                .IsUnique()
                .HasFilter(null);
        });
        builder.Entity<AppUserRoleRow>(IsInTenant);
    }

    private void IsInTenant<TRow>(EntityTypeBuilder<TRow> row)
        where TRow : class
    {
        row.Property<Guid?>(IdentityModuleTables.TenantIdColumn);
        row.HasQueryFilter(r => EF.Property<Guid?>(r, IdentityModuleTables.TenantIdColumn) == CurrentTenantId);
    }

    private void StampTenant()
    {
        foreach (var added in ChangeTracker.Entries().Where(entry => entry.State == EntityState.Added))
        {
            if (added.Metadata.FindProperty(IdentityModuleTables.TenantIdColumn) is not null)
                added.Property(IdentityModuleTables.TenantIdColumn).CurrentValue = CurrentTenantId;
        }
    }
}
