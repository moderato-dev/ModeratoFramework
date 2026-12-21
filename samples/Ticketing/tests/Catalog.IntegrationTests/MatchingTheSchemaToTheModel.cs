using Catalog.Infrastructure.Database;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Catalog.IntegrationTests;

/// <summary>
/// The migrations own the schema, the DbContext only maps it (ADR-0005): drift fails here, not in the first query. One test
/// per DbContext of the module.
/// </summary>
[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_CatalogDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<CatalogDbContext>(api.Services);
}
