using Moderato.Modules.Tenants.Infrastructure.Database;
using Moderato.Modules.Tenants.Tests.Fixtures;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Tenants.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingTheTenantsModule(
    TenantsDatabase database
) : IClassFixture<TenantsDatabase>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_model()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);

        await SchemaAssert.MatchesModelAsync<TenantsDbContext>(app.Services);
    }
}
