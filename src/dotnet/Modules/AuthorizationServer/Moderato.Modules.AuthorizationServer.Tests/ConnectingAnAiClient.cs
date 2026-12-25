using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Mcp;
using Moderato.Authorization;
using Moderato.Modularity;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ConnectingAnAiClient(
    ConnectAppFixture database
) : IClassFixture<ConnectAppFixture>
{
    private const string OwnHost = "mcp.app.test";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("https://app.test/mcp", "https://app.test/.well-known/oauth-protected-resource/mcp")]
    [InlineData("https://mcp.app.test/", "https://mcp.app.test/.well-known/oauth-protected-resource/")]
    public async Task Without_a_token_the_mcp_endpoint_says_where_to_connect(string address, string metadata)
    {
        await using var app = await StartAsync();
        using var client = ClientFor(app, address);
        using var initialize = JsonContent.Create(new { });

        using var refused = await client.PostAsync(new Uri(address), initialize, Cancel);
        var resource = await client.GetFromJsonAsync<JsonElement>(metadata, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal($"Bearer resource_metadata=\"{metadata}\"", refused.Headers.WwwAuthenticate.ToString());
        Assert.Equal(address, resource.GetProperty("resource").GetString());
    }

    [Theory]
    [InlineData("offline_access read", new[] { "find_accounts" })]
    [InlineData("offline_access read open", new[] { "find_accounts", "open_account" })]
    public async Task With_its_token_it_sees_the_tools_of_its_permission_groups(string scope, string[] expected)
    {
        await using var app = await StartAsync();
        await app.GiveRolesAsync("ida", "teller");
        var tokens = await app.ConnectAsync("ida", scope: scope);
        using var http = ClientFor(app, "https://app.test/mcp");
        http.DefaultRequestHeaders.Authorization = new("Bearer", tokens.AccessToken);

        await using var client = await ModelContextProtocol.Client.McpClient.CreateAsync(
            new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint = new Uri("https://app.test/mcp"),
                    TransportMode = HttpTransportMode.StreamableHttp,
                },
                http),
            cancellationToken: Cancel);

        var tools = await client.ListToolsAsync(cancellationToken: Cancel);
        Assert.Equal(expected, tools.Select(tool => tool.Name).Order());
    }

    [Fact]
    public async Task Its_token_does_not_reach_an_action_that_is_only_in_the_app()
    {
        await using var app = await StartAsync();
        await app.GiveRolesAsync("ida", "teller");
        var tokens = await app.ConnectAsync("ida", scope: "offline_access read open");
        using var http = ClientFor(app, "https://app.test");
        http.DefaultRequestHeaders.Authorization = new("Bearer", tokens.AccessToken);

        using var refused = await http.PostAsync(new Uri("/refunds", UriKind.Relative), content: null, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }

    private Task<ConnectApp> StartAsync() => ConnectApp.StartAsync(
        database,
        arrange: builder =>
        {
            builder.AddModule<AccountsModule>();
            builder.Services.AddScoped<RefundHandler>();
            builder.AddModeratoMcp(mcp => mcp.WithoutAudit("accounts"));
        },
        map: app =>
        {
            app.MapPost("/refunds", ([FromServices] RefundHandler handler) => handler.Handle())
                .RequireAuthorization(IdentityApp.OpenAccounts);
            app.MapModeratoMcp("/mcp", mcp => mcp.AddModules());
            app.MapModeratoMcp("/", mcp => mcp.AddModules()).RequireHost(OwnHost);
        });

    private static HttpClient ClientFor(ConnectApp app, string address)
    {
        var client = ((TestServer)app.App.Services.GetRequiredService<IServer>()).CreateClient();
        client.BaseAddress = new Uri(address);
        return client;
    }

    internal sealed class AccountsModule : IModule, IModuleWithMcp
    {
        public string Name => "accounts";

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<AccountTools>();
    }
}

[OnlyInApp]
public sealed class RefundHandler
{
    public string Handle() => $"refunded by {this}";
}

[McpServerToolType]
public sealed class AccountTools
{
    [McpServerTool]
    [Authorize(Policy = IdentityApp.ReadAccounts)]
    public static string FindAccounts() => "accounts";

    [McpServerTool]
    [Authorize(Policy = IdentityApp.OpenAccounts)]
    public static string OpenAccount() => "opened";
}
