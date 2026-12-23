using Catalog.Infrastructure.Database;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Catalog.IntegrationTests;

[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_CatalogDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<CatalogDbContext>(api.Services);
}
