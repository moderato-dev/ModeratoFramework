using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class HostingAModuleOnItsOwnDatabase(
    TestModuleHost module
) : IClassFixture<TestModuleHost>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_module_fixture_migrates_only_its_module_and_starts_the_host()
    {
        using var client = module.CreateAnonymousClient();

        var response = await client.GetAsync(new Uri("/api/test-module/time", UriKind.Relative), Cancellation);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            1,
            await Sql.ScalarAsync<int>(module.Database.ConnectionString, "SELECT COUNT(*) FROM dbo.Greetings"));
        var seen = module.Services.GetRequiredService<IConfiguration>()[
            $"ConnectionStrings:{TestModuleHost.ConnectionName}"];
        Assert.Equal(module.Database.ConnectionString, seen);
    }
}
