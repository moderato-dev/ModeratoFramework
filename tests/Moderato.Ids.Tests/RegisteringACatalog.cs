using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Ids.Tests;

/// <summary>
/// A module registers its catalog once (<c>services.AddIds(BankingIds.Catalog)</c>); the API and database layers read every
/// registered catalog as <c>IEnumerable&lt;IIdCatalog&gt;</c>.
/// </summary>
public sealed class RegisteringACatalog
{
    [Fact]
    public void Adds_the_catalog_as_a_singleton_IIdCatalog()
    {
        var services = new ServiceCollection();

        services.AddIds(TestsIds.Catalog);

        var descriptor = Assert.Single(services);
        Assert.Equal(typeof(IIdCatalog), descriptor.ServiceType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Same(TestsIds.Catalog, descriptor.ImplementationInstance);
    }

    [Fact]
    public void Adds_the_same_catalog_once_when_two_modules_register_it()
    {
        var services = new ServiceCollection();

        services.AddIds(TestsIds.Catalog).AddIds(TestsIds.Catalog);

        Assert.Single(services);
    }

    [Fact]
    public void Keeps_the_catalogs_of_other_modules()
    {
        var services = new ServiceCollection();

        services.AddIds(TestsIds.Catalog).AddIds(new OtherModuleIds());

        Assert.Equal(2, services.Count);
    }

    [Fact]
    public void Rejects_a_missing_catalog() => Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddIds(null!));

    private sealed class OtherModuleIds : IIdCatalog
    {
        public void Accept(IIdVisitor visitor) => ArgumentNullException.ThrowIfNull(visitor);
    }
}
