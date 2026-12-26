using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;

namespace Moderato.MultiTenancy.AspNetCore.Tests;

/// <summary>
/// The request's <see cref="ICurrentUser"/> comes from the signed-in principal's user ID claim; never a token.
/// </summary>
public sealed class SettingTheCurrentUser
{
    [Fact]
    public async Task Takes_the_user_id_from_the_name_identifier_claim()
    {
        await using var app = await TestApp.StartAsync(MapUserEcho);
        using var client = app.CreateClient(userId: "alice");

        Assert.Equal("alice", await GetUserAsync(client));
    }

    [Fact]
    public async Task Leaves_an_anonymous_request_without_a_user()
    {
        await using var app = await TestApp.StartAsync(MapUserEcho);
        using var client = app.CreateClient(userId: null, tenantId: null);

        Assert.Equal("anonymous", await GetUserAsync(client));
    }

    [Fact]
    public async Task Takes_the_first_configured_claim_type_the_principal_has()
    {
        await using var app = await TestApp.StartAsync(MapUserEcho,
            services => services.Configure<CurrentUserOptions>(options =>
            {
                options.UserIdClaimTypes.Clear();
                options.UserIdClaimTypes.Add("sub");
                options.UserIdClaimTypes.Add("oid");
            }),
            authentication => authentication.UserIdClaimType = "oid");
        using var client = app.CreateClient(userId: "object-42");

        Assert.Equal("object-42", await GetUserAsync(client));
    }

    [Fact]
    public async Task Exposes_the_signed_in_principals_claims_for_authorization_and_leaves_the_request_principal()
    {
        await using var app = await TestApp.StartAsync(web => web.MapGet("/principal",
            (ICurrentUser user, Microsoft.AspNetCore.Http.HttpContext http) =>
                http.User.Claims.All(claim => user.Principal.HasClaim(claim.Type, claim.Value)) && !http.User.HasClaim(
                    claim => claim.Type == "moderato:user-id")
                    ? "request"
                    : "other"));
        using var client = app.CreateClient(userId: "alice");

        Assert.Equal(
            "request",
            await client.GetStringAsync(
                new Uri("/principal", UriKind.Relative),
                TestContext.Current.CancellationToken));
    }

    private static void MapUserEcho(WebApplication app) =>
        app.MapGet("/me", (ICurrentUser user) => user.UserId ?? "anonymous");

    private static Task<string> GetUserAsync(HttpClient client) =>
        client.GetStringAsync(new Uri("/me", UriKind.Relative), TestContext.Current.CancellationToken);
}
