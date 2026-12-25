using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.Context;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class GivingApplicationsPermissions(
    ConnectAppFixture fixture
) : IClassFixture<ConnectAppFixture>
{
    private const string Everything = "offline_access read open";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("offline_access", new string[0])]
    [InlineData("offline_access read", new[] { IdentityApp.ReadAccounts })]
    [InlineData(Everything, new[] { IdentityApp.OpenAccounts, IdentityApp.ReadAccounts })]
    public async Task A_call_has_the_permissions_of_the_groups_it_asked_for(string scope, string[] expected)
    {
        var app = fixture.App;
        await app.GiveRolesAsync("ada", "teller");

        var tokens = await app.ConnectAsync("ada", scope: scope);

        Assert.Equal(expected, (await app.WhoAmIAsync(tokens)).Permissions);
        Assert.Equal(
            expected.Contains(IdentityApp.OpenAccounts) ? HttpStatusCode.OK : HttpStatusCode.Forbidden,
            await app.StatusOfPostAsync(tokens));
    }

    [Fact]
    public async Task A_call_never_gets_more_than_the_role_of_its_user()
    {
        var app = fixture.App;
        await app.GiveRolesAsync("bea", "auditor");

        var tokens = await app.ConnectAsync("bea", scope: Everything);

        Assert.Equal([IdentityApp.ReadAccounts], (await app.WhoAmIAsync(tokens)).Permissions);
        Assert.Equal(HttpStatusCode.Forbidden, await app.StatusOfPostAsync(tokens));
    }

    [Fact]
    public async Task A_role_the_user_loses_after_connecting_counts_at_the_next_call()
    {
        var app = fixture.App;
        await app.GiveRolesAsync("cleo", "teller");
        var tokens = await app.ConnectAsync("cleo", scope: Everything);
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfPostAsync(tokens));

        await app.App.Users.SetRolesAsync(
            AppUserId.Parse((await app.WhoAmIAsync(tokens)).UserId!, null),
            [],
            Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, await app.StatusOfPostAsync(tokens));
    }

    [Fact]
    public async Task An_application_cannot_ask_for_a_group_it_may_not_have()
    {
        var app = fixture.App;
        await app.RegisterAsync(ConnectApp.Desktop with { ClientId = "reader", PermissionGroups = [ConnectApp.Read] });
        using var browser = await app.SignInAsync("dora");

        using var response = await browser.NavigateAsync(
            ConnectApp.AuthorizeUrl(("client_id", "reader"), ("scope", Everything)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            $"error:{Errors.InvalidRequest}",
            await response.Content.ReadAsStringAsync(Cancel),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_group_taken_away_from_an_application_ends_at_its_next_token()
    {
        await using var app = await ConnectApp.StartAsync(fixture);
        await app.GiveRolesAsync("emma", "teller");
        var tokens = await app.ConnectAsync("emma", scope: Everything);

        await app.RegisterAsync(ConnectApp.Desktop with { PermissionGroups = [ConnectApp.Read] });
        using var refreshed = await app.RefreshAsync(tokens);
        var next = await ConnectApp.TokensInAsync(refreshed);
        await app.RegisterAsync(ConnectApp.Desktop);
        using var again = await app.RefreshAsync(next);

        Assert.Equal([IdentityApp.ReadAccounts], (await app.WhoAmIAsync(next)).Permissions);
        Assert.Equal(
            [IdentityApp.ReadAccounts],
            (await app.WhoAmIAsync(await ConnectApp.TokensInAsync(again))).Permissions);
    }

    [Fact]
    public async Task An_endpoint_for_both_gives_the_same_user_with_a_session_and_with_a_token()
    {
        var app = fixture.App;
        await app.GiveRolesAsync("fien", "teller");
        using var browser = await app.SignInAsync("fien");
        var tokens = await app.ConnectAsync("fien", scope: Everything);

        using var withoutHeader = await browser.PostFormAsync(
            new Uri(Browser.Origin, ConnectApp.Accounts),
            new Dictionary<string, string>());
        using var session = await browser.SendJsonAsync(HttpMethod.Post, ConnectApp.Accounts);

        Assert.Equal(HttpStatusCode.BadRequest, withoutHeader.StatusCode);
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        Assert.Equal(
            (await app.WhoAmIAsync(tokens)).UserId,
            (await session.Content.ReadFromJsonAsync<MeResponse>(Cancel))!.UserId);
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfPostAsync(tokens));
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await app.StatusOfPostAsync(tokens with { AccessToken = "not-a-token" }));
    }

    [Fact]
    public async Task Every_endpoint_that_does_not_say_so_refuses_a_token()
    {
        var app = fixture.App;
        await app.GiveRolesAsync("gwen", "teller");
        var tokens = await app.ConnectAsync("gwen", scope: Everything);
        var endpoints = app.App.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<RequiresAccessTokenMetadata>() is null
                && endpoint.Metadata.GetMetadata<AcceptsAccessTokenMetadata>() is null)
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(method => (
                    Method: method,
                    Path: endpoint.RoutePattern.RawText!,
                    IsProtected: endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null)))
            .ToList();

        Assert.Contains(endpoints, endpoint => endpoint is { Path: "/accounts", IsProtected: true });
        foreach (var (method, path, isProtected) in endpoints)
        {
            var withToken = await StatusAsync(app, method, path, tokens.AccessToken);
            var expected = isProtected
                ? HttpStatusCode.Unauthorized
                : await StatusAsync(app, method, path, token: null);
            Assert.True(expected == withToken, $"{method} {path}: {withToken}, expected {expected}.");
        }
    }

    [Theory]
    [InlineData(ApplicationKind.WebApplication, WorkChannels.Web)]
    [InlineData(ApplicationKind.McpClient, WorkChannels.Mcp)]
    [InlineData(ApplicationKind.ApiClient, WorkChannels.Api)]
    public async Task The_audit_names_the_application_and_its_channel(ApplicationKind kind, string channel)
    {
        var app = fixture.App;
        await app.RegisterAsync(ConnectApp.Desktop with { ClientId = $"caller-{channel}", Kind = kind });

        var me = await app.WhoAmIAsync(await app.ConnectAsync("hanna", clientId: $"caller-{channel}"));

        Assert.Equal(($"caller-{channel}", channel), (me.Application, me.Channel));
    }

    private static async Task<HttpStatusCode> StatusAsync(ConnectApp app, string method, string path, string? token)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.Add("X-CSRF", "1");
        if (token is not null)
            request.Headers.Authorization = new("Bearer", token);
        using var response = await app.Client.SendAsync(request, Cancel);
        return response.StatusCode;
    }
}
