using Banking.Domain.Shared.Branches;
using Moderato.Units.Primitives;

namespace Banking.IntegrationTests.Fixtures;

internal static class TestBranches
{
    public static Region Region(TimeProvider time) =>
        Banking.Domain.Shared.Branches.Region.Create(NewSlug(), "Flanders", time).Value;

    public static Branch Branch(Region region, TimeProvider time) =>
        Banking.Domain.Shared.Branches.Branch.Create(region, NewSlug(), "Ghent", time).Value;

    private static UnitSlug NewSlug() => UnitSlug.From(Guid.CreateVersion7().ToString());
}
