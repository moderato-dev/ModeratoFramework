using Moderato.Testing.Integration.EntityFrameworkCore;
using ModeratoModule.Infrastructure.Database;
using ModeratoModule.IntegrationTests.Fixtures;

namespace ModeratoModule.IntegrationTests;

/// <summary>
/// The migrations own the schema, the DbContext only maps it (ADR-0005): drift fails here, not in the first query. One test
/// per DbContext of the module.
/// </summary>
[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    ModeratoModuleApi api
) : IClassFixture<ModeratoModuleApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_ModeratoModuleDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<ModeratoModuleDbContext>(api.Services);
}
