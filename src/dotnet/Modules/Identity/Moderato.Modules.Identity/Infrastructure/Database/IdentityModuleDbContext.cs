using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.Identity.Domain;

namespace Moderato.Modules.Identity.Infrastructure.Database;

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
        builder.Entity<IdentityModuleUser>(user =>
        {
            user.Property(u => u.PasswordHash).HasColumnType(Unbounded);
            user.Property(u => u.SecurityStamp).HasColumnType(Unbounded);
            user.Property(u => u.ConcurrencyStamp).HasColumnType(Unbounded);
            user.Property(u => u.PhoneNumber).HasColumnType(Unbounded);
            user.Property<Guid>(IdentityModuleTables.SessionStampColumn);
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
            role.HasKey(r => r.Id).IsClustered(false);
            role.HasIndex(r => new { r.UserId, r.UnitId, r.Role }).IsUnique().IsClustered().HasFilter(null);
            role.HasIndex(r => r.Role);
            role.HasIndex(r => r.UnitId).HasFilter("[UnitId] IS NOT NULL");
            role.Property(r => r.Role)
                .HasMaxLength(StringLengths.Default)
                .UseCollation(IdentityModuleTables.KeyCollation);
            role.HasOne<IdentityModuleUser>().WithMany().HasForeignKey(r => r.UserId);
        });
        builder.Entity<UserSessionRow>(session =>
        {
            session.ToTable(IdentityModuleTables.UserSessionsTableName);
            session.Property(s => s.Id).ValueGeneratedNever();
            session.Property(s => s.SessionId).HasMaxLength(64).UseCollation(IdentityModuleTables.KeyCollation);
            session.Property(s => s.Scheme).HasMaxLength(IdentityModuleTables.LoginProviderMaxLength);
            session.Property(s => s.UserAgent).HasMaxLength(512);
            session.Property(s => s.IpAddress).HasMaxLength(64);
            session.HasIndex(s => s.SessionId).IsUnique();
            session.HasIndex(s => new { s.UserId, s.SignedInAt });
            session.HasIndex(s => s.SignedInAt);
            session.HasOne<IdentityModuleUser>().WithMany().HasForeignKey(s => s.UserId);
        });
        builder.Entity<SecondStepRow>(step =>
        {
            step.ToTable(IdentityModuleTables.SecondStepsTableName);
            step.HasKey(s => s.UserId);
            step.Property(s => s.UserId).ValueGeneratedNever();
            step.Property(s => s.AuthenticatorKey).HasColumnType(Unbounded);
            step.Property(s => s.RecoveryCodeHashes).HasColumnType(Unbounded);
            step.HasOne<IdentityModuleUser>().WithOne().HasForeignKey<SecondStepRow>(s => s.UserId);
        });
        builder.Entity<UserProfile>(profile =>
        {
            profile.ToTable(IdentityModuleTables.UserProfilesTableName);
            profile.HasKey(p => p.UserId).HasName(IdentityModuleTables.UserProfileKey);
            profile.Property(p => p.UserId).ValueGeneratedNever();
            profile.Property(p => p.Language).HasMaxLength(StringLengths.Code);
            profile.Property(p => p.TimeZone).HasMaxLength(StringLengths.Code);
            profile.Property(p => p.FieldValues).HasColumnType(Unbounded);
            profile.Ignore(p => p.Fields);
            profile.HasOne<IdentityModuleUser>().WithOne().HasForeignKey<UserProfile>(p => p.UserId);
            profile.HasVersion();
        });
        builder.Entity<Invitation>(invitation =>
        {
            invitation.ToTable(IdentityModuleTables.InvitationsTableName);
            invitation.Property(i => i.Id).ValueGeneratedNever();
            invitation.Property(i => i.TokenHash)
                .HasMaxLength(64)
                .UseCollation(IdentityModuleTables.KeyCollation)
                .IsConcurrencyToken();
            invitation.Property(i => i.RoleList).HasColumnType(Unbounded);
            invitation.Ignore(i => i.Roles);
            invitation.HasIndex(i => i.TokenHash).IsUnique();
            invitation.HasIndex(i => i.Email, IdentityModuleTables.InvitationEmailIndex).IsUnique();
        });
        builder.Entity<Role>(role =>
        {
            role.ToTable(IdentityModuleTables.ManagedRolesTableName);
            role.Property(r => r.Id).ValueGeneratedNever();
            role.Property(r => r.Key).UseCollation(IdentityModuleTables.KeyCollation);
            role.Property(r => r.Name).HasMaxLength(StringLengths.Name);
            role.Property(r => r.PermissionList).HasColumnType(Unbounded);
            role.Ignore(r => r.Permissions);
            role.HasIndex(r => r.Key, IdentityModuleTables.RoleKeyIndex).IsUnique();
            role.HasIndex(r => r.Name, IdentityModuleTables.RoleNameIndex).IsUnique().HasFilter("[Name] IS NOT NULL");
            role.HasVersion();
            role.HasAuditColumns();
        });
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
