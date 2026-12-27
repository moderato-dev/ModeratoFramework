using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units;
using Moderato.Units.EntityFrameworkCore;
using Moderato.Units.Primitives;
using Xunit.Sdk;

namespace Moderato.Testing.Integration.EntityFrameworkCore.Tests;

public sealed class DeclaringTheUnitOfEveryEntity
{
    [Fact]
    public void Every_entity_without_a_level_is_listed()
    {
        using var services = Build(new ServiceCollection().AddModeratoUnits());

        var message = Assert.ThrowsAny<XunitException>(
            () => UnitAssert.EveryEntityDeclaresItsUnit<DepotContext>(services)).Message;

        Assert.Equal(
            ["- Forgotten"],
            message.Split(Environment.NewLine).Where(line => line.StartsWith("- ", StringComparison.Ordinal)));
    }

    [Fact]
    public void An_app_without_units_passes()
    {
        using var services = Build(new ServiceCollection().AddSingleton<UnitContextAccessor>());

        UnitAssert.EveryEntityDeclaresItsUnit<DepotContext>(services);
    }

    private static ServiceProvider Build(IServiceCollection services) =>
        services
            .AddDbContext<DepotContext>(options => options.UseSqlServer("Server=unused").UseUnitIsolation())
            .BuildServiceProvider();
}

public sealed class Depot(
    UnitId id,
    UnitSlug slug,
    string name
) : Unit(id, slug, name);

public sealed class Shelf
{
    public long Id { get; set; }
}

public sealed class Carrier
{
    public long Id { get; set; }
}

public sealed class Forgotten
{
    public long Id { get; set; }
}

public sealed class DepotContext(
    DbContextOptions<DepotContext> options
) : DbContext(options),
    IUnitIsolatedDbContext
{
    public UnitIsolation UnitIsolation { get; } = new(new UnitContextAccessor());

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Depot>().IsUnit();
        modelBuilder.Entity<Shelf>().IsOwnedBy<Depot>();
        modelBuilder.Entity<Carrier>().IsSharedAcrossUnits();
        modelBuilder.Entity<Forgotten>();
    }
}
