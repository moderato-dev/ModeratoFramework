using System.Net;
using Moderato.Testing.Integration;
using ModeratoApp.FlowTests.Fixtures;

namespace ModeratoApp.FlowTests;

[Trait("Category", "slow")]
public sealed class RunningTheHostAsAWhole(
    ModeratoAppApi api
) : IClassFixture<ModeratoAppApi>
{
    [Fact]
    public async Task The_host_is_ready_on_its_migrated_database()
    {
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetAsync(
            new Uri("/health/ready", UriKind.Relative),
            TestContext.Current.CancellationToken);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.True(
            response.Headers.Contains("Moderato-App-Version"),
            "Every response states the app version (ADR-0046).");
    }
}
