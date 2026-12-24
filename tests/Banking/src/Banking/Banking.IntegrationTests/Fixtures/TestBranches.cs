using Banking.Application.Contracts.Branches;
using Moderato.Units.Primitives;

namespace Banking.IntegrationTests.Fixtures;

internal static class TestBranches
{
    public static UnitId NewId() => UnitId.From(Guid.CreateVersion7());

    public static Region Region(UnitId id) => new() { Id = id, Slug = SlugOf(id), Name = "Flanders" };

    public static Branch Branch(UnitId id, UnitId region) =>
        new() { Id = id, ParentId = region, Slug = SlugOf(id), Name = "Ghent" };

    public static UnitSlug SlugOf(UnitId id) => UnitSlug.From(id.ToString());
}
