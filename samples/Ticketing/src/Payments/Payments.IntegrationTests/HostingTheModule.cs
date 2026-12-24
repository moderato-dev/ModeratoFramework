using System.Net;
using Moderato.Testing.Integration;
using Payments.IntegrationTests.Fixtures;

namespace Payments.IntegrationTests;

[Trait("Category", "slow")]
public sealed class HostingTheModule(
    PaymentsApi api
) : IClassFixture<PaymentsApi>
{
    [Fact]
    public async Task The_host_is_ready_with_the_module_installed_on_its_migrated_database()
    {
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetAsync(
            new Uri("/health/ready", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }
}
