using Catalog.Domain.Shared;

namespace Catalog.Domain.Tests;

public sealed class NamingTheModule
{
    [Fact]
    public void The_module_name_is_camelCase()
    {
        Assert.Matches("^[a-z][a-zA-Z0-9]*$", CatalogNames.Module);
    }

    [Fact]
    public void The_schema_is_the_module_name()
    {
        Assert.Equal(CatalogNames.Module, CatalogNames.Schema);
    }
}
