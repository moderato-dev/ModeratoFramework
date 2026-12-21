using Microsoft.EntityFrameworkCore;

namespace RoleBench;

// Unit levels under the tenant (unit-data-model.md option A): Organization → Workspace → Project.
public enum UnitLevel : byte { Organization = 1, Workspace = 2, Project = 3 }

// Ancestor keys stamped on the unit itself; units never move (UN-D1).
public sealed class Unit
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = "";
    public UnitLevel Level { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? WorkspaceId { get; set; }
}

// One row = (user, role, scope). Scope shape: tenant-wide (all unit keys null), organization, workspace or project.
// Users only (owner decision 2026-12-21); inheritance is a property of the role, in code.
public sealed class RoleAssignment
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    public string TenantId { get; set; } = "";
    public Guid? OrganizationId { get; set; }
    public Guid? WorkspaceId { get; set; }
    public Guid? ProjectId { get; set; }
    public string Role { get; set; } = "";
}

// Business row, project-owned: TenantId + own level key + stamped ancestor keys (option A).
public sealed class Item
{
    public Guid Id { get; set; }
    public string TenantId { get; set; } = "";
    public Guid OrganizationId { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid ProjectId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Title { get; set; } = "";
}

// Shape C: precomputed visible-project set per user (expanded inheritance; tenant-wide grants are not expanded).
public sealed class VisibleProject
{
    public Guid UserId { get; set; }
    public string TenantId { get; set; } = "";
    public Guid ProjectId { get; set; }
}

public sealed class BenchDbContext(DbContextOptions<BenchDbContext> options) : DbContext(options)
{
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<RoleAssignment> Assignments => Set<RoleAssignment>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<VisibleProject> VisibleProjects => Set<VisibleProject>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Unit>(e =>
        {
            e.Property(x => x.TenantId).HasMaxLength(63).IsUnicode(false);
        });
        b.Entity<RoleAssignment>(e =>
        {
            e.ToTable("RoleAssignments");
            e.Property(x => x.TenantId).HasMaxLength(63).IsUnicode(false);
            e.Property(x => x.Role).HasMaxLength(32).IsUnicode(false);
            e.HasIndex(x => new { x.UserId, x.TenantId }, "IX_RoleAssignments_User")
                .IncludeProperties(x => new { x.Role, x.OrganizationId, x.WorkspaceId, x.ProjectId });
        });
        b.Entity<Item>(e =>
        {
            e.Property(x => x.TenantId).HasMaxLength(63).IsUnicode(false);
            e.Property(x => x.Title).HasMaxLength(100);
            e.HasIndex(x => new { x.TenantId, x.CreatedAt, x.Id }, "IX_Items_Tenant_Created");
            e.HasIndex(x => new { x.TenantId, x.ProjectId, x.CreatedAt, x.Id }, "IX_Items_Project_Created");
            e.HasIndex(x => new { x.TenantId, x.WorkspaceId, x.CreatedAt, x.Id }, "IX_Items_Workspace_Created");
            e.HasIndex(x => new { x.TenantId, x.OrganizationId, x.CreatedAt, x.Id }, "IX_Items_Organization_Created");
        });
        b.Entity<VisibleProject>(e =>
        {
            e.Property(x => x.TenantId).HasMaxLength(63).IsUnicode(false);
            e.HasKey(x => new { x.UserId, x.TenantId, x.ProjectId });
        });
    }
}

// Role registry in code (ADR-0039 style): permission set, allowed levels, InheritsDownward.
public static class Roles
{
    public const string ItemsRead = "items.read";

    public sealed record RoleDef(string Name, bool InheritsDownward, string[] Permissions);

    public static readonly RoleDef[] All =
    [
        new("TenantAdmin", true, [ItemsRead, "items.write", "admin"]),
        new("OrgManager", true, [ItemsRead, "items.write"]),
        new("Coordinator", true, [ItemsRead]),
        new("Teacher", false, [ItemsRead, "items.write"]),
        new("Viewer", false, [ItemsRead]),       // non-inheriting: on a workspace it does not reach project rows
        new("Auditor", false, ["reports.read"]), // no items.read
    ];

    public static string[] Granting(string permission) =>
        All.Where(r => r.Permissions.Contains(permission)).Select(r => r.Name).ToArray();

    public static string[] GrantingInherited(string permission) =>
        All.Where(r => r.InheritsDownward && r.Permissions.Contains(permission)).Select(r => r.Name).ToArray();
}
