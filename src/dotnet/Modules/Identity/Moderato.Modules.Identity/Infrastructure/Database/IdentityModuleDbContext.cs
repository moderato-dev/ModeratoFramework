using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.Identity.Domain;
using Moderato.Modules.Identity.Infrastructure.Database.Configurations;

namespace Moderato.Modules.Identity.Infrastructure.Database;

// ADR-0036: no Identity roles, roles come from the app's one role source. Login keys fit a SQL Server index key.
internal class IdentityModuleDbContext : IdentityUserContext<IdentityModuleUser, Guid>
{
    public IdentityModuleDbContext(DbContextOptions<IdentityModuleDbContext> options)
        : base(options)
    {
    }

    protected IdentityModuleDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<AppUserRoleRow> AppUserRoles => Set<AppUserRoleRow>();

    public DbSet<Role> ManagedRoles => Set<Role>();

    public DbSet<UserSessionRow> UserSessions => Set<UserSessionRow>();

    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    public DbSet<SecondStepRow> SecondSteps => Set<SecondStepRow>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    // The roles of now, not a decision about the user: their sessions follow them.
    internal bool IsRoleRefresh { get; set; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var joining = Joining();
        if (joining.Count > 0)
            AddDefaultRoles(joining, [.. DefaultRoles()]);

        EndSessionsOfChangedUsers();
        BeforeSave();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var joining = Joining();
        if (joining.Count > 0)
            AddDefaultRoles(joining, await DefaultRoles().ToListAsync(cancellationToken));

        EndSessionsOfChangedUsers();
        BeforeSave();
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected virtual void BeforeSave()
    {
    }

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
        builder.ApplyConfiguration(new IdentityModuleUserEntityTypeConfiguration());
        builder.ApplyConfiguration(new IdentityUserClaimEntityTypeConfiguration());
        builder.ApplyConfiguration(new IdentityUserLoginEntityTypeConfiguration());
        builder.ApplyConfiguration(new IdentityUserTokenEntityTypeConfiguration());
        builder.ApplyConfiguration(new AppUserRoleEntityTypeConfiguration());
        builder.ApplyConfiguration(new UserSessionEntityTypeConfiguration());
        builder.ApplyConfiguration(new SecondStepEntityTypeConfiguration());
        builder.ApplyConfiguration(new UserProfileEntityTypeConfiguration());
        builder.ApplyConfiguration(new InvitationEntityTypeConfiguration());
        builder.ApplyConfiguration(new RoleEntityTypeConfiguration());
    }

    // Here: a change with UserManager counts too (another password = another security stamp). A change of a role itself
    // (deleted, default for everyone) ends nothing: the permissions follow at the next role refresh.
    private void EndSessionsOfChangedUsers()
    {
        var entries = ChangeTracker.Entries().ToList();
        var isRoleItself = entries.Exists(entry => entry is { Entity: Role, State: not EntityState.Unchanged });
        var withOtherRoles = entries
            .Where(entry => entry.State is EntityState.Added or EntityState.Deleted)
            .Select(entry => entry.Entity switch
            {
                AppUserRoleRow role when !isRoleItself && !IsRoleRefresh => role.UserId,
                IdentityUserClaim<Guid> { ClaimType: ClaimTypes.Role } claim => claim.UserId,
                _ => (Guid?)null,
            })
            .ToHashSet();
        foreach (var user in ChangeTracker.Entries<IdentityModuleUser>().Where(
            user => user.State is EntityState.Modified or EntityState.Unchanged))
        {
            var isBlocked = user.Property(u => u.IsEnabled) is { OriginalValue: true, CurrentValue: false };
            var stamp = user.Property(u => u.SecurityStamp);
            if (isBlocked || stamp.OriginalValue != stamp.CurrentValue || withOtherRoles.Contains(user.Entity.Id))
                user.Property<Guid>(IdentityModuleTables.SessionStampColumn).CurrentValue = Guid.NewGuid();
        }
    }

    // Here, not in the app user store: a user made with UserManager gets the default roles too.
    private List<IdentityModuleUser> Joining() =>
    [
        .. ChangeTracker.Entries<IdentityModuleUser>()
            .Where(user => user.State == EntityState.Added)
            .Select(user => user.Entity),
    ];

    private IQueryable<string> DefaultRoles() => ManagedRoles.AsNoTracking().Where(r => r.IsDefault).Select(r => r.Key);

    private void AddDefaultRoles(List<IdentityModuleUser> joining, List<string> roles)
    {
        foreach (var user in joining)
        {
            var given = AppUserRoles.Local
                .Where(row => row.UserId == user.Id && row.UnitId is null)
                .Select(row => row.Role);
            AppUserRoles.AddRange(
                roles.Except([.. given], StringComparer.Ordinal).Select(
                    role => new AppUserRoleRow { UserId = user.Id, Role = role }));
        }
    }
}
