using Moderato.Testing.Integration.EntityFrameworkCore;
using ModeratoModule.Infrastructure.Database;
using ModeratoModule.IntegrationTests.Fixtures;

namespace ModeratoModule.IntegrationTests;

[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    ModeratoModuleApi api
) : IClassFixture<ModeratoModuleApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_ModeratoModuleDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<ModeratoModuleDbContext>(api.Services);
}
