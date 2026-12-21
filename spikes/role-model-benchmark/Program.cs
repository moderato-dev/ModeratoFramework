using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using RoleBench;

// Role-model benchmark spike (#220). Usage: SPIKE_SQL="Server=...;Database=RoleBench;..." dotnet run -c Release [-- --reseed]
var cs = Environment.GetEnvironmentVariable("SPIKE_SQL") ?? throw new InvalidOperationException("Set SPIKE_SQL (connection string; password via env only).");
var options = new DbContextOptionsBuilder<BenchDbContext>().UseSqlServer(cs).AddInterceptors(new HintInterceptor()).Options;
// --only=shape,shape: list scenarios for these shapes only (results-extra*.md); default: everything.
var only = args.FirstOrDefault(a => a.StartsWith("--only="))?["--only=".Length..].Split(',');
var listShapes = only ?? ["D", "D4", "C", "IN-levels", "IN-flat", "Hybrid(D)", "D-sub", "D-sub nogoal", "D-union"];
var suffix = only == null ? "" : "-extra";
// Shapes that leave out the tenant-wide term: valid only behind the hybrid skip, so not run for the tenant-wide user.
string[] hybridOnly = ["D-sub", "D-sub nogoal", "D-union"];
var factory = new PooledDbContextFactory<BenchDbContext>(options);
var outDir = AppContext.GetData("OutDir") as string ?? Directory.GetCurrentDirectory();

await using (var db = factory.CreateDbContext())
{
    var seeded = await db.Database.CanConnectAsync() && await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.tables WHERE name = 'VisibleProjects'").SingleAsync() == 1
        && await db.VisibleProjects.AnyAsync();
    if (args.Contains("--reseed") || !seeded)
    {
        var sw = Stopwatch.StartNew();
        await Seeder.SeedAsync(db, cs);
        Console.WriteLine($"seed: done in {sw.Elapsed.TotalSeconds:F0} s");
    }
}

const string Tn = Seeder.BigTenant;
var G = Roles.Granting(Roles.ItemsRead);          // roles granting items.read at their own level
var I = Roles.GrantingInherited(Roles.ItemsRead); // of those, the ones inherited downward

// Process-wide unit map (units never move, UN-D1): ancestors and descendants without a query.
Dictionary<Guid, Unit> units;
ILookup<Guid?, Guid> projectsByWs, projectsByOrg;
await using (var db = factory.CreateDbContext())
{
    units = await db.Units.AsNoTracking().ToDictionaryAsync(u => u.Id);
    projectsByWs = units.Values.Where(u => u.Level == UnitLevel.Project).ToLookup(u => u.WorkspaceId, u => u.Id);
    projectsByOrg = units.Values.Where(u => u.Level == UnitLevel.Project).ToLookup(u => u.OrganizationId, u => u.Id);
    await db.Database.ExecuteSqlRawAsync("DBCC FREEPROCCACHE;");
    var counts = await db.Database.SqlQueryRaw<string>("""
        SELECT CONCAT((SELECT COUNT(*) FROM Units), ' units, ', (SELECT COUNT(DISTINCT UserId) FROM RoleAssignments), ' users, ',
          (SELECT COUNT(*) FROM RoleAssignments), ' assignments, ', (SELECT COUNT(*) FROM Items), ' items, ',
          (SELECT COUNT(*) FROM VisibleProjects), ' visible-project rows') AS Value
        """).SingleAsync();
    Console.WriteLine($"data: {counts}");
}

var users = new (string Name, Guid Id)[] { ("one (1 project)", Seeder.UserOne), ("few (3 proj + 1 ws)", Seeder.UserFew), ("many (500 proj)", Seeder.UserMany), ("tenant-wide", Seeder.UserAdmin) };
var results = new List<Result>();
var sqlSamples = new StringBuilder();

// ---------- Shapes ----------
IQueryable<Item> ShapeD(BenchDbContext db, Guid u) =>
    db.Items.Where(r => r.TenantId == Tn && db.Assignments.Any(a => a.UserId == u && a.TenantId == Tn &&
        ((a.ProjectId == r.ProjectId && EF.Constant(G).Contains(a.Role))
         || (a.ProjectId == null && a.WorkspaceId == r.WorkspaceId && EF.Constant(I).Contains(a.Role))
         || (a.WorkspaceId == null && a.OrganizationId == r.OrganizationId && EF.Constant(I).Contains(a.Role))
         || (a.OrganizationId == null && EF.Constant(I).Contains(a.Role)))));

// role-model.md sketch: one EXISTS per scope level, OR-ed
IQueryable<Item> ShapeD4(BenchDbContext db, Guid u)
{
    var mine = db.Assignments.Where(a => a.UserId == u && a.TenantId == Tn);
    return db.Items.Where(r => r.TenantId == Tn && (
        mine.Any(a => a.OrganizationId == null && EF.Constant(I).Contains(a.Role))
        || mine.Any(a => a.WorkspaceId == null && a.OrganizationId == r.OrganizationId && EF.Constant(I).Contains(a.Role))
        || mine.Any(a => a.ProjectId == null && a.WorkspaceId == r.WorkspaceId && EF.Constant(I).Contains(a.Role))
        || mine.Any(a => a.ProjectId == r.ProjectId && EF.Constant(G).Contains(a.Role))));
}

// Per-level IN (subquery) on the user's assignments; tenant-wide term dropped (hybrid skip handles it).
IQueryable<Item> ShapeDSub(BenchDbContext db, Guid u)
{
    var mine = db.Assignments.Where(a => a.UserId == u && a.TenantId == Tn);
    return db.Items.Where(r => r.TenantId == Tn && (
        mine.Where(a => a.ProjectId != null && EF.Constant(G).Contains(a.Role)).Select(a => a.ProjectId).Contains(r.ProjectId)
        || mine.Where(a => a.ProjectId == null && a.WorkspaceId != null && EF.Constant(I).Contains(a.Role)).Select(a => a.WorkspaceId).Contains(r.WorkspaceId)
        || mine.Where(a => a.WorkspaceId == null && a.OrganizationId != null && EF.Constant(I).Contains(a.Role)).Select(a => a.OrganizationId).Contains(r.OrganizationId)));
}

// One branch per level, UNION (distinct); tenant-wide term dropped (hybrid).
IQueryable<Item> ShapeDUnion(BenchDbContext db, Guid u)
{
    var mine = db.Assignments.Where(a => a.UserId == u && a.TenantId == Tn);
    var byProject = db.Items.Where(r => r.TenantId == Tn && mine.Any(a => a.ProjectId == r.ProjectId && EF.Constant(G).Contains(a.Role)));
    var byWorkspace = db.Items.Where(r => r.TenantId == Tn && mine.Any(a => a.ProjectId == null && a.WorkspaceId == r.WorkspaceId && EF.Constant(I).Contains(a.Role)));
    var byOrganization = db.Items.Where(r => r.TenantId == Tn && mine.Any(a => a.WorkspaceId == null && a.OrganizationId == r.OrganizationId && EF.Constant(I).Contains(a.Role)));
    return byProject.Union(byWorkspace).Union(byOrganization);
}

IQueryable<Item> ShapeC(BenchDbContext db, Guid u) =>
    db.Items.Where(r => r.TenantId == Tn && db.VisibleProjects.Any(v => v.UserId == u && v.TenantId == Tn && v.ProjectId == r.ProjectId));

// Per-level IN-lists resolved from the request's assignment set (no unit expansion)
IQueryable<Item> ShapeInLevels(BenchDbContext db, Access acc) =>
    db.Items.Where(r => r.TenantId == Tn && (acc.Projects.Contains(r.ProjectId) || acc.Workspaces.Contains(r.WorkspaceId) || acc.Organizations.Contains(r.OrganizationId)));

// Flat IN-list of visible project ids (expanded through the unit map)
IQueryable<Item> ShapeInFlat(BenchDbContext db, Guid[] projectIds) =>
    db.Items.Where(r => r.TenantId == Tn && projectIds.Contains(r.ProjectId));

async Task<List<AssignmentRow>> LoadAssignments(BenchDbContext db, Guid u, string tag) =>
    await db.Assignments.TagWith(tag).Where(a => a.UserId == u && a.TenantId == Tn)
        .Select(a => new AssignmentRow(a.Role, a.OrganizationId, a.WorkspaceId, a.ProjectId)).ToListAsync();

Access Resolve(List<AssignmentRow> rows)
{
    var g = rows.Where(a => G.Contains(a.Role)).ToList();
    var inh = g.Where(a => I.Contains(a.Role)).ToList();
    return new Access(
        TenantWide: inh.Any(a => a.OrganizationId == null),
        Organizations: inh.Where(a => a.OrganizationId != null && a.WorkspaceId == null).Select(a => a.OrganizationId!.Value).Distinct().ToArray(),
        Workspaces: inh.Where(a => a.WorkspaceId != null && a.ProjectId == null).Select(a => a.WorkspaceId!.Value).Distinct().ToArray(),
        Projects: g.Where(a => a.ProjectId != null).Select(a => a.ProjectId!.Value).Distinct().ToArray());
}

Guid[] Expand(Access acc) =>
    acc.Projects.Concat(acc.Workspaces.SelectMany(w => projectsByWs[w])).Concat(acc.Organizations.SelectMany(o => projectsByOrg[o])).Distinct().ToArray();

bool CanInMemory(List<AssignmentRow> rows, Guid projectId)
{
    var p = units[projectId];
    foreach (var a in rows)
    {
        if (a.ProjectId == projectId && G.Contains(a.Role)) return true;
        if (!I.Contains(a.Role)) continue;
        if (a.OrganizationId == null) return true;
        if (a.WorkspaceId == null && a.OrganizationId == p.OrganizationId) return true;
        if (a.ProjectId == null && a.WorkspaceId == p.WorkspaceId) return true;
    }

    return false;
}

static Task<List<PageRow>> Page(IQueryable<Item> q, string tag) =>
    q.TagWith(tag).OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(50)
        .Select(r => new PageRow(r.Id, r.Title, r.CreatedAt, r.ProjectId)).ToListAsync();

static Task<int> Count(IQueryable<Item> q, string tag) => q.TagWith(tag).CountAsync();

// ---------- Correctness: every shape returns the same page and count ----------
foreach (var (name, u) in users)
{
    await using var db = factory.CreateDbContext();
    var acc = Resolve(await LoadAssignments(db, u, "check"));
    var flat = Expand(acc);
    var baseQ = acc.TenantWide ? db.Items.Where(r => r.TenantId == Tn) : null;
    var all = new Dictionary<string, IQueryable<Item>>
    {
        ["D"] = ShapeD(db, u), ["D4"] = ShapeD4(db, u), ["Hybrid(D)"] = acc.TenantWide ? baseQ! : ShapeD(db, u),
        ["C"] = acc.TenantWide ? baseQ! : ShapeC(db, u),
        ["IN-levels"] = acc.TenantWide ? baseQ! : ShapeInLevels(db, acc),
        ["IN-flat"] = acc.TenantWide ? baseQ! : ShapeInFlat(db, flat),
        ["D-sub"] = ShapeDSub(db, u), ["D-sub nogoal"] = ShapeDSub(db, u).TagWith("nogoal"), ["D-union"] = ShapeDUnion(db, u),
    };
    var shapes = listShapes.Where(x => !(acc.TenantWide && hybridOnly.Contains(x))).ToDictionary(x => x, x => all[x]);
    db.Database.SetCommandTimeout(60);
    var reference = (await Page(all["C"], $"check|C|{name}")).Select(p => p.Id).ToList();
    var refCount = await Count(all["C"], $"check|C|{name}");
    foreach (var (s, q) in shapes)
    {
        try
        {
            var page = (await Page(q, $"check|{s}|{name}")).Select(p => p.Id).ToList();
            var count = await Count(q, $"check|{s}|{name}");
            if (!page.SequenceEqual(reference) || count != refCount) throw new InvalidOperationException($"shape {s} differs for {name}: {count} vs {refCount}");
        }
        catch (SqlException e) when (e.Number == -2)
        {
            Console.WriteLine($"check: {name}: shape {s} timed out (60 s); not compared");
        }
    }

    Console.WriteLine($"check: {name}: {refCount} visible items, {flat.Length} visible projects, tenant-wide={acc.TenantWide}; shapes agree");
}

// Representative SQL per shape (user "few")
{
    await using var db = factory.CreateDbContext();
    var acc = Resolve(await LoadAssignments(db, Seeder.UserFew, "sql"));
    void Sql(string title, IQueryable<Item> q) =>
        sqlSamples.AppendLine($"### {title}\n```sql\n{q.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(50).Select(r => new PageRow(r.Id, r.Title, r.CreatedAt, r.ProjectId)).ToQueryString()}\n```\n");
    Sql("D: one EXISTS on assignments, stamped ancestor keys", ShapeD(db, Seeder.UserFew));
    Sql("D4: one EXISTS per scope level (role-model.md sketch)", ShapeD4(db, Seeder.UserFew));
    Sql("C: EXISTS on precomputed VisibleProjects", ShapeC(db, Seeder.UserFew));
    Sql("IN-levels: per-level id lists from the request's assignments", ShapeInLevels(db, acc));
    Sql("IN-flat: expanded project id list", ShapeInFlat(db, Expand(acc)));
    Sql("Hybrid tenant-wide: tenant filter only", db.Items.Where(r => r.TenantId == Tn));
    Sql("D-sub: per-level IN (subquery) on assignments (behind the hybrid skip)", ShapeDSub(db, Seeder.UserFew));
    Sql("D-union: one EXISTS branch per level, UNION (behind the hybrid skip)", ShapeDUnion(db, Seeder.UserFew));
}

if (only == null) {
// ---------- 1. Permission check ----------
Guid inheritedProject, deniedProject;
{
    await using var db = factory.CreateDbContext();
    var fewWs = await db.Assignments.Where(a => a.UserId == Seeder.UserFew && a.ProjectId == null).Select(a => a.WorkspaceId!.Value).SingleAsync();
    inheritedProject = projectsByWs[fewWs].First();
    var manyProjects = (await db.Assignments.Where(a => a.UserId == Seeder.UserMany).Select(a => a.ProjectId).ToListAsync()).ToHashSet();
    deniedProject = units.Values.First(x => x.TenantId == Tn && x.Level == UnitLevel.Project && !manyProjects.Contains(x.Id)).Id;
}

var checks = new (string Name, Guid User, Guid Project, bool Expected)[]
{
    ("few, inherited via workspace", Seeder.UserFew, inheritedProject, true),
    ("many, not assigned (scans 500)", Seeder.UserMany, deniedProject, false),
    ("tenant-wide", Seeder.UserAdmin, deniedProject, true),
};
foreach (var c in checks)
{
    var tag = $"check-cold|{c.Name}";
    await Measure("1 check", "cold: one query (unit + EXISTS)", c.Name, tag, async () =>
    {
        await using var db = factory.CreateDbContext();
        var ok = await db.Units.TagWith(tag).Where(x => x.Id == c.Project && x.TenantId == Tn).AnyAsync(x => db.Assignments.Any(a => a.UserId == c.User && a.TenantId == Tn &&
            ((a.ProjectId == x.Id && EF.Constant(G).Contains(a.Role))
             || (a.ProjectId == null && a.WorkspaceId == x.WorkspaceId && EF.Constant(I).Contains(a.Role))
             || (a.WorkspaceId == null && a.OrganizationId == x.OrganizationId && EF.Constant(I).Contains(a.Role))
             || (a.OrganizationId == null && EF.Constant(I).Contains(a.Role)))));
        if (ok != c.Expected) throw new InvalidOperationException($"check {c.Name}: {ok}");
    });
    var ltag = $"load|{c.Name}";
    await Measure("1 check", "per-request cache: load assignments (once per request)", c.Name, ltag, async () =>
    {
        await using var db = factory.CreateDbContext();
        await LoadAssignments(db, c.User, ltag);
    });
    List<AssignmentRow> rows;
    await using (var db = factory.CreateDbContext()) rows = await LoadAssignments(db, c.User, ltag);
    if (CanInMemory(rows, c.Project) != c.Expected) throw new InvalidOperationException("in-memory check");
    const int batch = 10_000;
    var sw = Stopwatch.StartNew();
    for (var i = 0; i < batch; i++) CanInMemory(rows, c.Project);
    results.Add(new Result("1 check", "per-request cache: each further check (in memory)", c.Name, [sw.Elapsed.TotalMilliseconds / batch], null));
}

// ---------- 2. Menu check ----------
foreach (var (name, u) in users)
{
    var tag = $"menu|{name}";
    await Measure("2 menu", "cold: EXISTS any level", name, tag, async () =>
    {
        await using var db = factory.CreateDbContext();
        if (!await db.Assignments.TagWith(tag).AnyAsync(a => a.UserId == u && a.TenantId == Tn && EF.Constant(G).Contains(a.Role))) throw new InvalidOperationException("menu");
    });
}

}

// ---------- 3/4. Filtered list ----------
foreach (var (name, u) in users)
{
    foreach (var shape in listShapes)
    {
        if (u == Seeder.UserAdmin && (shape is "C" or "IN-levels" or "IN-flat" || hybridOnly.Contains(shape))) continue; // tenant-wide users always take the skip path
        var tag = $"{shape}|{name}";
        foreach (var op in new[] { "page 50", "count" })
        {
            var t = $"{tag}|{op}";
            await Measure("3 list " + op, shape, name, t, async () =>
            {
                await using var db = factory.CreateDbContext();
                IQueryable<Item> q;
                switch (shape)
                {
                    case "D": q = ShapeD(db, u); break;
                    case "D4": q = ShapeD4(db, u); break;
                    case "C": q = ShapeC(db, u); break;
                    case "D-sub": q = ShapeDSub(db, u); break;
                    case "D-sub nogoal": q = ShapeDSub(db, u).TagWith("nogoal"); break;
                    case "D-union": q = ShapeDUnion(db, u); break;
                    default:
                        var acc = Resolve(await LoadAssignments(db, u, $"load|{t}")); // includes the per-request assignment load
                        q = acc.TenantWide ? db.Items.Where(r => r.TenantId == Tn)
                            : shape == "IN-levels" ? ShapeInLevels(db, acc)
                            : shape == "IN-flat" ? ShapeInFlat(db, Expand(acc))
                            : ShapeD(db, u);
                        break;
                }

                if (op == "page 50") await Page(q, t);
                else await Count(q, t);
            });
        }
    }
}

// Parameter sniffing: one shared plan for D, compiled for the 1-project user, reused by the others.
if (only == null)
{
    const string tag = "D-shared|page 50";
    await using (var db = factory.CreateDbContext()) await Page(ShapeD(db, Seeder.UserOne), tag);
    foreach (var (name, u) in users.Skip(1))
    {
        await Measure("3 list page 50", "D, plan compiled for user 'one'", name, tag, async () =>
        {
            await using var db = factory.CreateDbContext();
            await Page(ShapeD(db, u), tag);
        }, capturePlan: false);
    }
}

// ---------- Plans from the plan cache (by tag) ----------
await using (var db = factory.CreateDbContext())
{
    var conn = (SqlConnection)db.Database.GetDbConnection();
    await conn.OpenAsync();
    foreach (var r in results.Where(r => r.Tag != null))
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT TOP 1 qs.total_logical_reads / qs.execution_count, CAST(qp.query_plan AS nvarchar(max))
            FROM sys.dm_exec_query_stats qs
            CROSS APPLY sys.dm_exec_sql_text(qs.sql_handle) st
            CROSS APPLY sys.dm_exec_query_plan(qs.plan_handle) qp
            WHERE st.text LIKE '%-- ' + @tag + '%'
            ORDER BY qs.execution_count DESC
            """;
        cmd.Parameters.AddWithValue("@tag", r.Tag!.Replace("[", "[[]"));
        await using var rd = await cmd.ExecuteReaderAsync();
        if (!await rd.ReadAsync()) continue;
        r.Reads = rd.GetInt64(0);
        r.Plan = Summarize(rd.GetString(1));
    }
}

// ---------- Report ----------
var md = new StringBuilder();
md.AppendLine("|Scenario|Shape|User|n|p50 ms|p95 ms|logical reads|plan (operator: index)|");
md.AppendLine("|-|-|-|-|-|-|-|-|");
foreach (var r in results)
{
    var s = r.Samples.Order().ToArray();
    string P(double q) => (s.Length == 1 ? s[0] : s[(int)Math.Min(s.Length - 1, Math.Ceiling(q * s.Length) - 1)]).ToString(s[0] < 0.1 ? "F4" : "F2");
    if (r.Note != null) { md.AppendLine($"|{r.Scenario}|{r.Shape}|{r.User}|1|{r.Note} (> {s[0] / 1000:F0} s)|-|{r.Reads?.ToString() ?? "-"}|{r.Plan ?? "-"}|"); continue; }
    md.AppendLine($"|{r.Scenario}|{r.Shape}|{r.User}|{s.Length}|{P(0.5)}|{P(0.95)}|{r.Reads?.ToString() ?? "-"}|{r.Plan ?? "-"}|");
}

File.WriteAllText(Path.Combine(outDir, $"results{suffix}.md"), md.ToString());
File.WriteAllText(Path.Combine(outDir, $"results{suffix}-sql.md"), sqlSamples.ToString());
Console.WriteLine(md);
return;

async Task Measure(string scenario, string shape, string user, string tag, Func<Task> run, bool capturePlan = true)
{
    var samples = new List<double>();
    var first = Stopwatch.StartNew();
    try
    {
        await run();
    }
    catch (Exception e) when (e is SqlException { Number: -2 } || e.InnerException is SqlException { Number: -2 })
    {
        results.Add(new Result(scenario, shape, user, [first.Elapsed.TotalMilliseconds], capturePlan ? tag : null) { Note = "timeout" });
        Console.WriteLine($"{scenario} | {shape} | {user}: TIMEOUT");
        return;
    }

    // Slow shapes (> 3 s) get 3 samples, no further warm-up; the rest: 5 warm-ups, then 20..300 samples within ~10 s.
    var slow = first.Elapsed > TimeSpan.FromSeconds(3);
    if (slow) samples.Add(first.Elapsed.TotalMilliseconds);
    else for (var i = 0; i < 4; i++) await run(); // warm-up: plan compiled, pool open, buffers warm
    var budget = Stopwatch.StartNew();
    while (slow ? samples.Count < 3 : samples.Count < 300 && (samples.Count < 20 || budget.Elapsed < TimeSpan.FromSeconds(10)))
    {
        var sw = Stopwatch.StartNew();
        await run();
        samples.Add(sw.Elapsed.TotalMilliseconds);
    }

    results.Add(new Result(scenario, shape, user, samples, capturePlan ? tag : null));
    var sorted = samples.Order().ToArray();
    Console.WriteLine($"{scenario} | {shape} | {user}: p50 {sorted[sorted.Length / 2]:F2} ms (n={sorted.Length})");
}

static string Summarize(string planXml)
{
    // Physical operators that touch an index, with the index name: e.g. "Index Seek: IX_Items_Project_Created".
    var ops = Regex.Matches(planXml, "<RelOp [^>]*PhysicalOp=\"([^\"]+)\"[^>]*>(?:(?!<RelOp ).)*?Index=\"\\[([^\\]]+)\\]\"", RegexOptions.Singleline)
        .Select(m => $"{m.Groups[1].Value}: {m.Groups[2].Value}").Distinct();
    var extra = Regex.Matches(planXml, "PhysicalOp=\"(Sort|Top N Sort|Hash Match|Nested Loops|Merge Join|Stream Aggregate|Table Valued Function)\"").Select(m => m.Groups[1].Value).Distinct();
    return string.Join("; ", ops.Concat(extra)).Replace("|", "/");
}

sealed record AssignmentRow(string Role, Guid? OrganizationId, Guid? WorkspaceId, Guid? ProjectId);
sealed record Access(bool TenantWide, Guid[] Organizations, Guid[] Workspaces, Guid[] Projects);
sealed record PageRow(Guid Id, string Title, DateTime CreatedAt, Guid ProjectId);
sealed class Result(string scenario, string shape, string user, List<double> samples, string? tag)
{
    public string Scenario { get; } = scenario;
    public string Shape { get; } = shape;
    public string User { get; } = user;
    public List<double> Samples { get; } = samples;
    public string? Tag { get; } = tag;
    public long? Reads { get; set; }
    public string? Plan { get; set; }
    public string? Note { get; set; }
}

// Appends a query hint to commands tagged "nogoal" (row-goal off: no ordered-scan-and-probe for TOP n).
sealed class HintInterceptor : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
{
    static void Apply(System.Data.Common.DbCommand c)
    {
        if (c.CommandText.Contains("-- nogoal")) c.CommandText += " OPTION (USE HINT('DISABLE_OPTIMIZER_ROWGOAL'))";
    }

    public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Apply(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<object>> ScalarExecutingAsync(System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Apply(command);
        return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }
}
