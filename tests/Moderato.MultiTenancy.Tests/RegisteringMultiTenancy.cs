using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy.Primitives;
using Moderato.StronglyTypedValues;

namespace Moderato.MultiTenancy.Tests;

public sealed class RegisteringMultiTenancy
{
    [Fact]
    public void Registers_the_catalog_with_TenantId_so_the_api_and_database_layers_see_it()
    {
        using var provider = new ServiceCollection().AddModeratoMultiTenancy().BuildServiceProvider();

        Assert.Contains(MultiTenancyStronglyTypedValues.Catalog, provider.GetServices<IStronglyTypedValueCatalog>());
    }
}
