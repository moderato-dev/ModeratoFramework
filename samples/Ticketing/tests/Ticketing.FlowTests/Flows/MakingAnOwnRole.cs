using System.Net;
using Catalog.Application.Contracts;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Testing.Integration;
using Ticketing.FlowTests.Fixtures;

namespace Ticketing.FlowTests.Flows;

[Trait("Category", "slow")]
public sealed class MakingAnOwnRole(
    SignInTicketingApi api
) : IClassFixture<SignInTicketingApi>
{
    private const string Identity = "/api/moderato/identity";

    [Fact]
    public async Task A_user_with_a_role_the_admin_made_has_its_permissions()
    {
        var user = new FakeOidcUser("hanna", "Hanna Halls") { TenantId = Guid.Parse(TicketingApi.Acme) };
        var userId = await api.SignInAsync(user);
        Assert.DoesNotContain(CatalogPermissions.HallsManage, await PermissionsAsync(user));
        using var admin = await api.AdminAsync(TicketingApi.Acme, TestContext.Current.CancellationToken);

        using var created = await admin.SendAsync(
            HttpMethod.Post,
            $"{Identity}/roles",
            new SaveRoleRequest { Name = "Hall manager", Permissions = [CatalogPermissions.HallsManage] });
        await created.AssertStatusAsync(HttpStatusCode.Created);
        var role = await created.ReadAsync<RoleResponse>();
        using var given = await admin.SendAsync(HttpMethod.Put, $"{Identity}/users/{userId}/roles/{role.Role}");
        Assert.True(given.IsSuccessStatusCode, await given.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken));

        Assert.Contains(CatalogPermissions.HallsManage, await PermissionsAsync(user));
    }

    private async Task<string?[]> PermissionsAsync(FakeOidcUser user)
    {
        var session = await api.SessionAsync(user, "/bff/login");
        return
        [
            .. session!.Value.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()),
        ];
    }
}
