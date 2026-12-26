using System.Net;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RequiringAStrongerSignIn(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    // A token does not say how its user signed in, now or at the consent.
    [Fact]
    public async Task A_role_that_needs_a_second_step_does_nothing_with_a_token_and_another_role_does()
    {
        await using var app = await ConnectApp.StartAsync(
            database,
            arrange: builder => builder.AddModeratoSignInRequirements(
                requirements => requirements.ForRole("teller", SignInRequirement.SecondStep)));
        await app.GiveRolesAsync("ada", "teller");
        await app.GiveRolesAsync("bea", "auditor");

        using var refused = await app.CallAsync(await app.ConnectAsync("ada"));
        var other = await app.StatusOfCallAsync(await app.ConnectAsync("bea"));

        await refused.AssertProblemAsync(HttpStatusCode.Forbidden, BffProblemCodes.SignInInAppRequired);
        Assert.Equal(HttpStatusCode.OK, other);
    }
}
