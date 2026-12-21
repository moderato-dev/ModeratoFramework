using Moderato.Testing.Integration.EntityFrameworkCore;
using Payments.Infrastructure.Database;
using Payments.IntegrationTests.Fixtures;

namespace Payments.IntegrationTests;

/// <summary>
/// The migrations own the schema, the DbContext only maps it (ADR-0005): drift fails here, not in the first query. One
/// test per DbContext of the module.
/// </summary>
[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    PaymentsApi api
) : IClassFixture<PaymentsApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_PaymentsDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<PaymentsDbContext>(api.Services);
}
