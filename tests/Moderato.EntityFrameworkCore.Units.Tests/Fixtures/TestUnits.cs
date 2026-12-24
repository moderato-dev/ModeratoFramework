using Moderato.MultiTenancy.Primitives;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units.Tests.Fixtures;

public static class TestUnits
{
    public static readonly TenantId Acme = TenantId.From(Guid.Parse("0193a000-0000-7000-8000-000000000001"));
    public static readonly TenantId Globex = TenantId.From(Guid.Parse("0193a000-0000-7000-8000-000000000002"));

    public static readonly UnitId Core = UnitId.From(Guid.Parse("0193b000-0000-7000-8000-000000000001"));
    public static readonly UnitId Studio = UnitId.From(Guid.Parse("0193c000-0000-7000-8000-000000000001"));
    public static readonly UnitId Website = UnitId.From(Guid.Parse("0193c000-0000-7000-8000-000000000002"));

    public static readonly UnitPath InCore = UnitPath.Of<Workspace>(Core);
    public static readonly UnitPath InStudio = UnitPath.Of<Workspace>(Core).Then<Project>(Studio);
    public static readonly UnitPath InWebsite = UnitPath.Of<Workspace>(Core).Then<Project>(Website);

    public static readonly UnitTree Tree = new(
    [
        new UnitNode(typeof(Workspace), Core, ParentId: null),
        new UnitNode(typeof(Project), Studio, Core),
        new UnitNode(typeof(Project), Website, Core),
    ]);

    public static Workspace Workspace(UnitId id) => new() { Id = id, Slug = SlugOf(id), Name = "Workspace" };

    public static Project Project(UnitId id, UnitId workspace) =>
        new() { Id = id, ParentId = workspace, Slug = SlugOf(id), Name = "Project" };

    private static UnitSlug SlugOf(UnitId id) => UnitSlug.From(id.ToString());
}
