using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Domain;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Identity.Infrastructure.Database;

// ADR-0062: the tenant stands next to the user, its logins and its roles, never inside an id or a key they carry.
// Without a tenant (host scope): the users of the platform.
internal sealed class PerTenantIdentityModuleDbContext(
    DbContextOptions<PerTenantIdentityModuleDbContext> options,
    ITenantContext tenant,
    ManagedRoles? roles = null
) : IdentityModuleDbContext(options)
{
    public DbSet<NamedTenantAdmin> NamedTenantAdmins => Set<NamedTenantAdmin>();

    private Guid? CurrentTenantId => tenant.TenantId?.Value;

    // Here, not in a handler: a change with UserManager keeps the rule too.
    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        if (CurrentTenantId is not { } tenantId || roles?.TenantAdminRole is not { } adminRole)
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        var leaving = TenantAdminGuard.Leaving(ChangeTracker, adminRole);
        return leaving.Count == 0
            ? base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken)
            : TenantAdminGuard.SaveAsync(
                this,
                tenantId,
                adminRole,
                leaving,
                token => base.SaveChangesAsync(acceptAllChangesOnSuccess, token),
                cancellationToken);
    }

    protected override void BeforeSave()
    {
        foreach (var added in ChangeTracker.Entries().Where(entry => entry.State == EntityState.Added))
        {
            if (added.Metadata.FindProperty(IdentityModuleTables.TenantIdColumn) is not null)
                added.Property(IdentityModuleTables.TenantIdColumn).CurrentValue = CurrentTenantId;
        }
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
        builder.Entity<AppUserRoleRow>(role =>
        {
            IsInTenant(role);
            role.ToTable(table => table.HasCheckConstraint(
                "CK_AppUserRoles_UnitInTenant",
                "[UnitId] IS NULL OR [TenantId] IS NOT NULL"));
        });
        builder.Entity<Role>(role =>
        {
            IsInTenant(role);
            foreach (var index in role.Metadata.GetIndexes().ToList())
                role.Metadata.RemoveIndex(index);
            role.HasIndex([tenantId, nameof(Role.Key)], IdentityModuleTables.RoleKeyIndex)
                .IsUnique()
                .HasFilter(null);
            role.HasIndex([tenantId, nameof(Role.Name)], IdentityModuleTables.RoleNameIndex)
                .IsUnique()
                .HasFilter("[Name] IS NOT NULL");
        });
        builder.Entity<UserSessionRow>(IsInTenant);
        builder.Entity<Invitation>(invitation =>
        {
            IsInTenant(invitation);
            invitation.Metadata.RemoveIndex(
                invitation.Metadata.GetIndexes().Single(
                    index => index.Name == IdentityModuleTables.InvitationEmailIndex));
            invitation.HasIndex([tenantId, nameof(Invitation.Email)], IdentityModuleTables.InvitationEmailIndex)
                .IsUnique()
                .HasFilter(null);
        });
        builder.Entity<NamedTenantAdmin>(named =>
        {
            named.ToTable(IdentityModuleTables.NamedTenantAdminsTableName);
            IsInTenant(named);
            named.HasIndex(tenantId).IsUnique().HasFilter(null);
        });
    }

    private void IsInTenant<TRow>(EntityTypeBuilder<TRow> row)
        where TRow : class
    {
        row.Property<Guid?>(IdentityModuleTables.TenantIdColumn);
        row.HasQueryFilter(r => EF.Property<Guid?>(r, IdentityModuleTables.TenantIdColumn) == CurrentTenantId);
    }
}
