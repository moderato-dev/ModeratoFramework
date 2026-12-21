using Moderato.Testing.Integration.EntityFrameworkCore;
using Payments.Infrastructure.Database;
using Payments.IntegrationTests.Fixtures;

namespace Payments.IntegrationTests;

[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    PaymentsApi api
) : IClassFixture<PaymentsApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_PaymentsDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<PaymentsDbContext>(api.Services);
}
