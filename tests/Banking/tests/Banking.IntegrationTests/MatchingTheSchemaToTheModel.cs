using Banking.Infrastructure.Database;
using Banking.IntegrationTests.Fixtures;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Banking.IntegrationTests;

// <snippet:schema-matches-model>
// one test per DbContext, on the database the module's own migrations (MigrateUp) migrated.
/// <summary>
/// The migrations own the schema, the DbContext only maps it (ADR-0005): drift fails here, not in the first query.
/// </summary>
[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    BankingApi api
) : IClassFixture<BankingApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_BankingDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<BankingDbContext>(api.Services);
}
// </snippet:schema-matches-model>
