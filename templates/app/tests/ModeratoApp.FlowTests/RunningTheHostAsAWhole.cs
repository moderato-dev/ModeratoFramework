using System.Net;
using Moderato.Testing.Integration;
using ModeratoApp.FlowTests.Fixtures;

namespace ModeratoApp.FlowTests;

/// <summary>
/// The placeholder flow: replace it with the first real one (a use case in one module, the relay, the reaction in
/// another module), named after what the user achieves ("Paying for an order").
/// </summary>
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
