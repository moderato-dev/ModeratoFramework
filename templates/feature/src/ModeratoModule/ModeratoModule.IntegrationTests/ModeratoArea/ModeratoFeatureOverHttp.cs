using System.Net;
using Moderato.Testing.Integration;
//#if (requiresPermission || isCommand)
using ModeratoModule.Application.Contracts.ModeratoArea;
//#endif
using ModeratoModule.IntegrationTests.Fixtures;

namespace ModeratoModule.IntegrationTests.ModeratoArea;

[Trait("Category", "slow")]
public sealed class ModeratoFeatureOverHttp(
    ModeratoModuleApi api
) : IClassFixture<ModeratoModuleApi>
{
    private const string Route = "/api/moderato-module/moderato-area";

//#if (requiresPermission)
    [Fact]
    public async Task A_caller_with_the_permission_gets_the_success_response()
    {
        using var client = api.Client(ModeratoModuleApi.Tenant, "user-1", ModeratoFeaturePermissions.Required);

//#if (isCommand)
        using var response = await client.SendAsync(
            HttpMethod.Post,
            Route,
            new ModeratoFeatureRequest { Name = "Example" });
//#else
        using var response = await client.SendAsync(HttpMethod.Get, Route);
//#endif

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        using var other = api.Client(ModeratoModuleApi.Tenant, "user-2", "some.other.permission");
        using var anonymous = api.CreateAnonymousClient();

//#if (isCommand)
        using var forbidden = await other.SendAsync(
            HttpMethod.Post,
            Route,
            new ModeratoFeatureRequest { Name = "Example" });
        using var unauthorized = await anonymous.SendAsync(
            HttpMethod.Post,
            Route,
            new ModeratoFeatureRequest { Name = "Example" });
//#else
        using var forbidden = await other.SendAsync(HttpMethod.Get, Route);
        using var unauthorized = await anonymous.SendAsync(HttpMethod.Get, Route);
//#endif

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
//#else
    [Fact]
    public async Task Anyone_gets_the_success_response_without_signing_in()
    {
        using var anonymous = api.CreateAnonymousClient();

//#if (isCommand)
        using var response = await anonymous.SendAsync(
            HttpMethod.Post,
            Route,
            new ModeratoFeatureRequest { Name = "Example" });
//#else
        using var response = await anonymous.SendAsync(HttpMethod.Get, Route);
//#endif

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }
//#endif
}
