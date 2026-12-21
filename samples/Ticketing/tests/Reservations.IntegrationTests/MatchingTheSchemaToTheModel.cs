using Moderato.Testing.Integration.EntityFrameworkCore;
using Reservations.Infrastructure.Database;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests;

/// <summary>
/// The migrations own the schema, the DbContext only maps it (ADR-0005): drift fails here, not in the first query. One test
/// per DbContext of the module.
/// </summary>
[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_ReservationsDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<ReservationsDbContext>(api.Services);
}
