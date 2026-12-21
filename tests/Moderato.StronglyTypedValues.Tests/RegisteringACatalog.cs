using Microsoft.Extensions.DependencyInjection;

namespace Moderato.StronglyTypedValues.Tests;

/// <summary>
/// A module registers its catalog once (<c>services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog)</c>);
/// the API and database layers read every registered catalog as <c>IEnumerable&lt;IStronglyTypedValueCatalog&gt;</c>.
/// </summary>
public sealed class RegisteringACatalog
{
    [Fact]
    public void Adds_the_catalog_as_a_singleton_IStronglyTypedValueCatalog()
    {
        var services = new ServiceCollection();

        services.AddStronglyTypedValues(TestsStronglyTypedValues.Catalog);

        var descriptor = Assert.Single(services);
        Assert.Equal(typeof(IStronglyTypedValueCatalog), descriptor.ServiceType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Same(TestsStronglyTypedValues.Catalog, descriptor.ImplementationInstance);
    }

    [Fact]
    public void Adds_the_same_catalog_once_when_two_modules_register_it()
    {
        var services = new ServiceCollection();

        services.AddStronglyTypedValues(TestsStronglyTypedValues.Catalog).AddStronglyTypedValues(
            TestsStronglyTypedValues.Catalog);

        Assert.Single(services);
    }

    [Fact]
    public void Keeps_the_catalogs_of_other_modules()
    {
        var services = new ServiceCollection();

        services.AddStronglyTypedValues(TestsStronglyTypedValues.Catalog).AddStronglyTypedValues(new OtherModuleIds());

        Assert.Equal(2, services.Count);
    }

    [Fact]
    public void Adds_several_catalogs_in_one_call()
    {
        var services = new ServiceCollection();

        services.AddStronglyTypedValues(TestsStronglyTypedValues.Catalog, new OtherModuleIds());

        Assert.Equal(2, services.Count);
    }

    [Fact]
    public void Rejects_a_missing_catalog() =>
        Assert.Throws<ArgumentNullException>(
            () => new ServiceCollection().AddStronglyTypedValues((IStronglyTypedValueCatalog)null!));

    private sealed class OtherModuleIds : IStronglyTypedValueCatalog
    {
        public void Accept(IStronglyTypedValueVisitor visitor) => ArgumentNullException.ThrowIfNull(visitor);
    }
}
