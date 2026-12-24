using Microsoft.Extensions.DependencyInjection;
using Moderato.Units.Primitives;

namespace Moderato.Units.Tests;

public sealed class AUnitContextAccessor
{
    private static readonly UnitId North = UnitId.From(Guid.CreateVersion7());

    private static ServiceProvider Services() => new ServiceCollection().AddModeratoUnits().BuildServiceProvider();

    [Fact]
    public void Sets_the_unit_of_its_scope_only()
    {
        using var services = Services();
        using var scope = services.CreateScope();
        using var other = services.CreateScope();

        scope.ServiceProvider.GetRequiredService<UnitContextAccessor>().Set(UnitPath.Of<Location>(North));

        Assert.Equal(North, scope.ServiceProvider.GetRequiredService<IUnitContext>().Path?.Find<Location>());
        Assert.Null(other.ServiceProvider.GetRequiredService<IUnitContext>().Path);
    }

    [Fact]
    public void Belongs_to_one_unit()
    {
        var accessor = new UnitContextAccessor();
        accessor.Set(UnitPath.Of<Location>(North));

        accessor.Set(UnitPath.Of<Location>(North));

        Assert.Throws<InvalidOperationException>(
            () => accessor.Set(UnitPath.Of<Location>(UnitId.From(Guid.CreateVersion7()))));
    }
}
