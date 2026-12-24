using System.Net;
using Moderato.Testing.Integration.TestApp;
using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class HostingTheAppOnItsOwnDatabase(
    TestAppApi api
) : IClassFixture<TestAppApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_app_gets_the_connection_string_of_the_test_database()
    {
        using var client = api.CreateAnonymousClient();

        var seen = await client.GetStringAsync(new Uri("/settings/connection-string", UriKind.Relative), Cancellation);

        Assert.Equal(api.Database.ConnectionString, seen);
    }

    [Fact]
    public async Task The_app_reads_what_the_migrations_wrote()
    {
        using var client = api.CreateAnonymousClient();

        var greetings = await client.GetFromJsonAsync<string[]>(
            new Uri("/db/greetings", UriKind.Relative),
            Cancellation);

        Assert.Equal([TestMigrations.SeededGreeting], greetings!);
    }

    [Fact]
    public async Task Ports_run_on_the_fakes_the_fixture_configured()
    {
        using var client = api.CreateAnonymousClient();

        Assert.Equal(
            TestAppApi.FakeGreeting,
            await client.GetStringAsync(new Uri("/greeting", UriKind.Relative), Cancellation));
    }

    [Fact]
    public async Task Clients_sign_in_as_test_users()
    {
        using var client = api.CreateClientAs(
            user => user.WithId("u1").InTenant(TestTenants.Acme).WithPermissions(TestAppSettings.ReadAccounts));

        using var response = await client.GetAsync(new Uri("/accounts", UriKind.Relative), Cancellation);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public void The_clock_is_the_fake_of_the_factory() => Assert.Same(api.Factory.Time, api.Time);
}
