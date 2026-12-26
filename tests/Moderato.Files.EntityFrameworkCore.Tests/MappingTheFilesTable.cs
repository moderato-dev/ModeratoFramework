using Microsoft.Extensions.DependencyInjection;
using Moderato.Files.EntityFrameworkCore.Tests.Fixtures;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Files.EntityFrameworkCore.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MappingTheFilesTable(
    FilesDatabase database
) : IClassFixture<FilesDatabase>
{
    [Fact]
    public async Task The_migration_script_and_the_model_agree()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString, isCentral: true);

        await app.InTenantAsync(TestTenants.Acme, async services =>
        {
            await SchemaAssert.MatchesModelAsync(services.GetRequiredService<FilesDbContext>());
            return true;
        });
    }
}
