using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace RoleBench;

// Deterministic data set: ~10k units, 100k users, 500k assignments, 1M items, one big tenant + four small.
public static class Seeder
{
    public const string BigTenant = "t-big";

    // (tenant, organizations, workspaces per organization, projects per workspace, users, items)
    static readonly (string Tenant, int Orgs, int Ws, int Proj, int Users, int Items)[] Tenants =
    [
        (BigTenant, 20, 20, 15, 60_000, 600_000),
        ("t-1", 5, 8, 20, 10_000, 100_000),
        ("t-2", 5, 8, 20, 10_000, 100_000),
        ("t-3", 5, 8, 20, 10_000, 100_000),
        ("t-4", 5, 8, 20, 10_000, 100_000),
    ];

    const int TargetAssignments = 500_000;

    // Named users the benchmark queries (all in the big tenant).
    public static readonly Guid UserOne = new("00000000-0000-0000-0000-000000000001");   // 1 project assignment
    public static readonly Guid UserFew = new("00000000-0000-0000-0000-000000000002");   // 3 projects + 1 workspace (inherited)
    public static readonly Guid UserMany = new("00000000-0000-0000-0000-000000000003");  // 500 project assignments
    public static readonly Guid UserAdmin = new("00000000-0000-0000-0000-000000000004"); // tenant-wide TenantAdmin

    public static async Task SeedAsync(BenchDbContext db, string connectionString)
    {
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();
        var rnd = new Random(220);
        var units = new List<Unit>();
        var assignments = new List<RoleAssignment>();
        var items = new DataTable();
        var start = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var userCount = Tenants.Sum(t => t.Users);
        var perUser = (double)TargetAssignments / userCount; // ≈ 5

        foreach (var t in Tenants)
        {
            var tUnits = new List<Unit>();
            for (var o = 0; o < t.Orgs; o++)
            {
                var org = new Unit { Id = Guid.CreateVersion7(), TenantId = t.Tenant, Level = UnitLevel.Organization };
                tUnits.Add(org);
                for (var w = 0; w < t.Ws; w++)
                {
                    var ws = new Unit { Id = Guid.CreateVersion7(), TenantId = t.Tenant, Level = UnitLevel.Workspace, OrganizationId = org.Id };
                    tUnits.Add(ws);
                    for (var p = 0; p < t.Proj; p++)
                    {
                        tUnits.Add(new Unit { Id = Guid.CreateVersion7(), TenantId = t.Tenant, Level = UnitLevel.Project, OrganizationId = org.Id, WorkspaceId = ws.Id });
                    }
                }
            }

            units.AddRange(tUnits);
            var orgs = tUnits.Where(u => u.Level == UnitLevel.Organization).ToArray();
            var wss = tUnits.Where(u => u.Level == UnitLevel.Workspace).ToArray();
            var projs = tUnits.Where(u => u.Level == UnitLevel.Project).ToArray();

            for (var i = 0; i < t.Users; i++)
            {
                var user = Guid.CreateVersion7();
                if (rnd.Next(500) == 0)
                {
                    assignments.Add(new RoleAssignment { UserId = user, TenantId = t.Tenant, Role = "TenantAdmin" });
                    continue;
                }

                // 1..9 assignments, mean ≈ 5
                var n = 1 + rnd.Next((int)Math.Round(perUser * 2 - 1));
                for (var k = 0; k < n; k++)
                {
                    var roll = rnd.Next(100);
                    if (roll < 1)
                    {
                        var org = orgs[rnd.Next(orgs.Length)];
                        assignments.Add(new RoleAssignment { UserId = user, TenantId = t.Tenant, OrganizationId = org.Id, Role = "OrgManager" });
                    }
                    else if (roll < 13)
                    {
                        var ws = wss[rnd.Next(wss.Length)];
                        assignments.Add(new RoleAssignment { UserId = user, TenantId = t.Tenant, OrganizationId = ws.OrganizationId, WorkspaceId = ws.Id, Role = roll < 11 ? "Coordinator" : "Auditor" });
                    }
                    else
                    {
                        var p = projs[rnd.Next(projs.Length)];
                        assignments.Add(new RoleAssignment { UserId = user, TenantId = t.Tenant, OrganizationId = p.OrganizationId, WorkspaceId = p.WorkspaceId, ProjectId = p.Id, Role = roll < 73 ? "Teacher" : "Viewer" });
                    }
                }
            }

            if (t.Tenant == BigTenant)
            {
                AddNamedUsers(assignments, rnd, projs, wss);
            }

            if (items.Columns.Count == 0)
            {
                items.Columns.Add("Id", typeof(Guid));
                items.Columns.Add("TenantId", typeof(string));
                items.Columns.Add("OrganizationId", typeof(Guid));
                items.Columns.Add("WorkspaceId", typeof(Guid));
                items.Columns.Add("ProjectId", typeof(Guid));
                items.Columns.Add("CreatedAt", typeof(DateTime));
                items.Columns.Add("Title", typeof(string));
            }

            for (var i = 0; i < t.Items; i++)
            {
                var p = projs[rnd.Next(projs.Length)];
                items.Rows.Add(Guid.CreateVersion7(), t.Tenant, p.OrganizationId, p.WorkspaceId, p.Id, start.AddSeconds(rnd.Next(2 * 365 * 24 * 3600)), $"Item {i}");
            }
        }

        Console.WriteLine($"seed: {units.Count} units, {userCount} users, {assignments.Count} assignments, {items.Rows.Count} items");
        await Bulk(connectionString, "Units", ToTable(units, ("Id", u => u.Id), ("TenantId", u => u.TenantId), ("Level", u => (byte)u.Level), ("OrganizationId", u => u.OrganizationId), ("WorkspaceId", u => u.WorkspaceId)));
        await Bulk(connectionString, "RoleAssignments", ToTable(assignments, ("UserId", a => a.UserId), ("TenantId", a => a.TenantId), ("OrganizationId", a => a.OrganizationId), ("WorkspaceId", a => a.WorkspaceId), ("ProjectId", a => a.ProjectId), ("Role", a => a.Role)));
        await Bulk(connectionString, "Items", items);

        // Shape C: expand inherited grants into a per-user visible-project set (tenant-wide grants are skipped: hybrid).
        var granting = Roles.Granting(Roles.ItemsRead).ToHashSet();
        var inherited = Roles.GrantingInherited(Roles.ItemsRead).ToHashSet();
        var byWs = units.Where(u => u.Level == UnitLevel.Project).ToLookup(u => u.WorkspaceId);
        var byOrg = units.Where(u => u.Level == UnitLevel.Project).ToLookup(u => u.OrganizationId);
        var visible = new HashSet<(Guid, string, Guid)>();
        foreach (var a in assignments.Where(a => granting.Contains(a.Role)))
        {
            if (a.ProjectId is { } pid)
            {
                visible.Add((a.UserId, a.TenantId, pid));
            }
            else if (a.WorkspaceId is { } wid && inherited.Contains(a.Role))
            {
                foreach (var p in byWs[wid]) visible.Add((a.UserId, a.TenantId, p.Id));
            }
            else if (a.OrganizationId is { } oid && inherited.Contains(a.Role))
            {
                foreach (var p in byOrg[oid]) visible.Add((a.UserId, a.TenantId, p.Id));
            }
        }

        Console.WriteLine($"seed: {visible.Count} visible-project rows (shape C)");
        await Bulk(connectionString, "VisibleProjects", ToTable(visible.ToList(), ("UserId", v => v.Item1), ("TenantId", v => v.Item2), ("ProjectId", v => v.Item3)));
        await db.Database.ExecuteSqlRawAsync("UPDATE STATISTICS Items WITH FULLSCAN; UPDATE STATISTICS RoleAssignments WITH FULLSCAN; UPDATE STATISTICS VisibleProjects WITH FULLSCAN; UPDATE STATISTICS Units WITH FULLSCAN;");
    }

    static void AddNamedUsers(List<RoleAssignment> a, Random rnd, Unit[] projs, Unit[] wss)
    {
        RoleAssignment P(Guid u, Unit p, string role = "Teacher") => new() { UserId = u, TenantId = BigTenant, OrganizationId = p.OrganizationId, WorkspaceId = p.WorkspaceId, ProjectId = p.Id, Role = role };
        a.Add(P(UserOne, projs[rnd.Next(projs.Length)]));
        for (var i = 0; i < 3; i++) a.Add(P(UserFew, projs[rnd.Next(projs.Length)]));
        var ws = wss[rnd.Next(wss.Length)];
        a.Add(new RoleAssignment { UserId = UserFew, TenantId = BigTenant, OrganizationId = ws.OrganizationId, WorkspaceId = ws.Id, Role = "Coordinator" });
        foreach (var p in projs.OrderBy(_ => rnd.Next()).Take(500)) a.Add(P(UserMany, p));
        a.Add(new RoleAssignment { UserId = UserAdmin, TenantId = BigTenant, Role = "TenantAdmin" });
    }

    static DataTable ToTable<T>(IReadOnlyList<T> rows, params (string Name, Func<T, object?> Get)[] cols)
    {
        var t = new DataTable();
        foreach (var c in cols)
        {
            var type = rows.Select(r => c.Get(r)).FirstOrDefault(v => v is not null)?.GetType() ?? typeof(Guid);
            t.Columns.Add(c.Name, type);
        }

        foreach (var r in rows) t.Rows.Add(cols.Select(c => c.Get(r) ?? DBNull.Value).ToArray());
        return t;
    }

    static async Task Bulk(string cs, string table, DataTable data)
    {
        using var bulk = new SqlBulkCopy(cs, SqlBulkCopyOptions.TableLock) { DestinationTableName = table, BatchSize = 50_000, BulkCopyTimeout = 0 };
        foreach (DataColumn c in data.Columns) bulk.ColumnMappings.Add(c.ColumnName, c.ColumnName);
        await bulk.WriteToServerAsync(data);
        Console.WriteLine($"seed: {table} {data.Rows.Count} rows");
    }
}
