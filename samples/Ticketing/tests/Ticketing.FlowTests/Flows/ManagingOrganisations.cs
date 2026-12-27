using System.Net;
using System.Text.Json;
using Moderato.Modules.AuthorizationServer;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts.Queries;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts;
using Ticketing.FlowTests.Fixtures;
using Ticketing.Host.Seeding;

namespace Ticketing.FlowTests.Flows;

[Trait("Category", "slow")]
public sealed class ManagingOrganisations(
    SignInTicketingApi api
) : IClassFixture<SignInTicketingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_platform_administrator_signs_in_without_an_organisation_and_manages_the_platform()
    {
        await PlatformAdmin.CreateAsync(api.Factory.Services, Cancellation);
        await PlatformAdmin.CreateAsync(api.Factory.Services, Cancellation);

        var session = await api.SessionAsync(new FakeOidcUser("petra", "Petra"), "/bff/login");

        Assert.False(session!.Value.TryGetProperty("tenantId", out _));
        string[] expected =
        [
            .. TenantsPermissions.Platform,
            .. AuthorizationServerPermissions.Platform,
            ReservationsPermissions.SettingsManagePlatform,
            IdentityPermissions.UsersRead,
            IdentityPermissions.UsersDisable,
            IdentityPermissions.UsersEnable,
        ];
        Assert.Equal(
            expected.Order(),
            PermissionsOf(session.Value));
    }

    [Fact]
    public async Task Someone_without_an_organisation_signs_in_without_any_permission()
    {
        var session = await api.SessionAsync(new FakeOidcUser("nina", "Nina"), "/bff/login");

        Assert.True(session!.Value.GetProperty("isTenantMissing").GetBoolean());
        Assert.Empty(PermissionsOf(session.Value));
    }

    [Fact]
    public async Task An_administrator_of_an_organisation_does_not_see_the_others()
    {
        using var admin = api.Client(TicketingApi.Acme, "alice", [.. TenantsPermissions.All]);

        using var response = await admin.QueryAsync("/api/moderato/tenants", new TenantsQuery());

        await response.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    private static IEnumerable<string> PermissionsOf(JsonElement session) =>
        session.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()!).Order();
}
