using Moderato.Testing.Integration.EntityFrameworkCore;
using Reservations.Infrastructure.Database;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests;

[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_ReservationsDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<ReservationsDbContext>(api.Services);
}
