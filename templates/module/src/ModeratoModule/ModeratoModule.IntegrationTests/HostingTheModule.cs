using System.Net;
using Moderato.Testing.Integration;
using ModeratoModule.IntegrationTests.Fixtures;

namespace ModeratoModule.IntegrationTests;

[Trait("Category", "slow")]
public sealed class HostingTheModule(
    ModeratoModuleApi api
) : IClassFixture<ModeratoModuleApi>
{
    [Fact]
    public async Task The_module_is_ready_on_its_migrated_database_without_the_app()
    {
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetAsync(
            new Uri("/health/ready", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }
}
