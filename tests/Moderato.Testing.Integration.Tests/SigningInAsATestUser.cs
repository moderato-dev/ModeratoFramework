using System.Net;
using Moderato.Testing.Integration.TestApp;

namespace Moderato.Testing.Integration.Tests;

public sealed class SigningInAsATestUser(
    ModeratoWebApplicationFactory<Program> app
) : IClassFixture<ModeratoWebApplicationFactory<Program>>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static async Task<SignedInUser> MeAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<SignedInUser>("/me", Cancellation))!;

    [Fact]
    public async Task An_anonymous_client_gets_401_even_though_the_app_defaults_to_cookies()
    {
        using var client = app.CreateAnonymousClient();

        using var response = await client.GetAsync(new Uri("/me", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_client_as_a_user_is_signed_in_with_that_user_id()
    {
        using var client = app.CreateClientAs(user => user.WithId("u1"));

        var me = await MeAsync(client);

        Assert.Equal("u1", me.Id);
        Assert.Equal("u1", me.Name);
    }

    [Fact]
    public async Task Without_an_id_the_user_is_the_default_test_user()
    {
        using var client = app.CreateClientAs(TestUser.Default);

        Assert.Equal(TestUser.DefaultId, (await MeAsync(client)).Id);
    }

    [Fact]
    public async Task The_tenant_arrives_as_a_tenant_claim()
    {
        using var client = app.CreateClientAs(user => user.WithId("u1").InTenant(TestTenants.Acme));

        Assert.Equal(TestTenants.Acme, (await MeAsync(client)).TenantId);
    }

    [Fact]
    public async Task Permissions_arrive_as_permission_claims()
    {
        using var client = app.CreateClientAs(user => user.WithPermissions("accounts.open", "accounts.read"));

        Assert.Equal(["accounts.open", "accounts.read"], (await MeAsync(client)).Permissions);
    }

    [Fact]
    public async Task A_permission_satisfies_the_policy_with_the_same_name()
    {
        using var client = app.CreateClientAs(user => user.WithPermissions(TestAppSettings.ReadAccounts));

        using var response = await client.GetAsync(new Uri("/accounts", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_user_without_the_permission_gets_403()
    {
        using var client = app.CreateClientAs(user => user.WithPermissions("accounts.open"));

        using var response = await client.GetAsync(new Uri("/accounts", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Roles_arrive_as_role_claims()
    {
        using var client = app.CreateClientAs(user => user.WithRoles("teller"));

        var me = await MeAsync(client);

        Assert.Equal(["teller"], me.Roles);
        Assert.True(me.IsTeller);
    }

    [Theory]
    [InlineData("a,b")]
    [InlineData("")]
    [InlineData(" padded ")]
    [InlineData("line\nbreak")]
    public void A_value_that_cannot_travel_in_a_header_is_rejected(string value)
    {
        Assert.Throws<ArgumentException>(() => TestUser.Default.WithPermissions(value));
        Assert.Throws<ArgumentException>(() => TestUser.Default.WithRoles(value));
        Assert.Throws<ArgumentException>(() => TestUser.Default.WithId(value));
        Assert.Throws<ArgumentException>(() => TestUser.Default.InTenant(value));
    }
}
