using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Mcp;
using Moderato.Modularity;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RequiringAStrongerSignIn(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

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

    [Fact]
    public async Task A_permission_that_needs_a_second_step_says_so_to_a_token()
    {
        await using var app = await StartWithToolsAsync();
        await app.GiveRolesAsync("ada", "teller");
        var tokens = await app.ConnectAsync("ada", scope: "offline_access read open");
        var reader = await app.ConnectAsync("ada", scope: "offline_access read");

        using var refused = await PostAsync(app, tokens);
        using var notAllowed = await PostAsync(app, reader);

        await refused.AssertProblemAsync(HttpStatusCode.Forbidden, BffProblemCodes.SignInInAppRequired);
        Assert.Equal(HttpStatusCode.Forbidden, notAllowed.StatusCode);
        Assert.DoesNotContain(
            BffProblemCodes.SignInInAppRequired,
            await notAllowed.Content.ReadAsStringAsync(Cancel),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("offline_access read open", true)]
    [InlineData("offline_access read", false)]
    public async Task A_refused_tool_or_resource_says_so_only_to_who_has_its_permission(string scope, bool hasReason)
    {
        await using var app = await StartWithToolsAsync();
        await app.GiveRolesAsync("ada", "teller");
        var tokens = await app.ConnectAsync("ada", scope: scope);
        var http = ((TestServer)app.App.Services.GetRequiredService<IServer>()).CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", tokens.AccessToken);
        await using var client = await ModelContextProtocol.Client.McpClient.CreateAsync(
            new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint = new Uri("https://app.test/mcp"),
                    TransportMode = HttpTransportMode.StreamableHttp,
                },
                http,
                ownsHttpClient: true),
            cancellationToken: Cancel);

        var tools = await client.ListToolsAsync(cancellationToken: Cancel);
        var refused = await Assert.ThrowsAsync<McpProtocolException>(
            () => client.CallToolAsync("open_account", cancellationToken: Cancel).AsTask());

        var unread = await Assert.ThrowsAsync<McpProtocolException>(
            () => client.ReadResourceAsync(new Uri(AccountResources.Vault), cancellationToken: Cancel).AsTask());

        Assert.Equal("find_accounts", Assert.Single(tools).Name);
        Assert.All(
            [refused, unread],
            answer => Assert.Equal(
                hasReason,
                answer.Message.Contains(BffProblemCodes.SignInInAppRequired, StringComparison.Ordinal)));
    }

    private Task<ConnectApp> StartWithToolsAsync() => ConnectApp.StartAsync(
        database,
        arrange: builder =>
        {
            builder.AddModeratoSignInRequirements(
                requirements => requirements.ForPermission(IdentityApp.OpenAccounts, SignInRequirement.SecondStep));
            builder.AddModule<ConnectingAnAiClient.AccountsModule>();
            builder.AddModule<VaultModule>();
            builder.AddModeratoMcp(mcp => mcp.WithoutAudit("accounts"));
        },
        map: app => app.MapModeratoMcp("/mcp", mcp => mcp.AddModules()));

    private static async Task<HttpResponseMessage> PostAsync(ConnectApp app, Tokens tokens)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, ConnectApp.Accounts);
        request.Headers.Authorization = new("Bearer", tokens.AccessToken);
        return await app.Client.SendAsync(request, Cancel);
    }

    private sealed class VaultModule : IModule, IModuleWithMcp
    {
        public string Name => "vault";

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void AddMcp(McpModuleBuilder mcp) => mcp.AddResources<AccountResources>();
    }
}

[McpServerResourceType]
public sealed class AccountResources
{
    public const string Vault = "accounts://vault";

    [McpServerResource(UriTemplate = Vault)]
    [Authorize(Policy = IdentityApp.OpenAccounts)]
    public static string Open() => "the vault";
}
