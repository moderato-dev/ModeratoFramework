using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modularity;
using static Moderato.AspNetCore.Mcp.Tests.UsingToolsWithPermissions;

namespace Moderato.AspNetCore.Mcp.Tests;

public sealed class ChoosingTheEndpoints
{
    private static readonly string[] Everything =
        [Permissions.AccountsRead, Permissions.AccountsClose, Permissions.TicketsRead];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/mcp", new[] { "close_account", "find_accounts", "find_tickets" })]
    [InlineData("/mcp/support", new[] { "find_tickets" })]
    [InlineData("/mcp/readers", new[] { "find_accounts", "find_tickets" })]
    public async Task Each_endpoint_offers_the_modules_and_tools_the_app_chose(string address, string[] expected)
    {
        await using var app = await TestApp.StartAsync(app =>
        {
            app.MapModeratoMcp("/mcp", mcp => mcp.AddModules());
            app.MapModeratoMcp("/mcp/support", mcp => mcp.AddModule<SupportModule>());
            app.MapModeratoMcp("/mcp/readers", mcp => mcp
                .AddModule<BankingModule>("find_accounts")
                .AddModule<SupportModule>());
        });
        await using var client = await app.ConnectAsync($"http://localhost{address}", Everything);

        Assert.Equal(expected, await ToolsOf(client));
    }

    [Fact]
    public async Task Under_the_tenant_path_the_address_names_the_tenant()
    {
        await using var app = await TestApp.StartAsync(tenants: chosen => chosen.UsePath("/t/{tenant}"));
        await using var client = await app.ConnectAsync(
            "http://localhost/t/globex/mcp",
            Everything,
            TestTenants.Globex);

        Assert.Equal($"user-1 over mcp in {TestTenants.Globex}", await FindAccountsAsync(client));
    }

    [Fact]
    public async Task On_one_address_for_every_tenant_the_token_names_the_tenant()
    {
        await using var app = await TestApp.StartAsync();
        await using var acme = await app.ConnectAsync("http://localhost/mcp", Everything);
        await using var globex = await app.ConnectAsync("http://localhost/mcp", Everything, TestTenants.Globex);

        Assert.Equal($"user-1 over mcp in {TestTenants.Acme}", await FindAccountsAsync(acme));
        Assert.Equal($"user-1 over mcp in {TestTenants.Globex}", await FindAccountsAsync(globex));
    }

    [Fact]
    public async Task On_a_host_of_its_own_only_that_host_answers()
    {
        await using var app = await TestApp.StartAsync(
            app => app.MapModeratoMcp("/", mcp => mcp.AddModules()).RequireHost("mcp.example.com"));
        await using var client = await app.ConnectAsync("http://mcp.example.com/", Everything);

        Assert.Equal($"user-1 over mcp in {TestTenants.Acme}", await FindAccountsAsync(client));
        await Assert.ThrowsAsync<HttpRequestException>(() => app.ConnectAsync("http://www.example.com/", Everything));
    }

    [Fact]
    public async Task An_endpoint_takes_only_access_tokens_and_is_not_in_the_api_description()
    {
        await using var app = await TestApp.StartAsync();

        var endpoint = Assert.Single(app.Endpoints);
        Assert.NotNull(endpoint.Metadata.GetMetadata<RequiresAccessTokenMetadata>());
        Assert.Empty(EndpointCatalog.Describe(app.Services));
    }

    private static async Task<string> FindAccountsAsync(McpClient client) =>
        TextOf(await client.CallToolAsync("find_accounts", cancellationToken: Cancel));

    [Fact]
    public async Task An_app_without_tools_starts_with_an_endpoint_for_every_module()
    {
        await using var app = await TestApp.StartAsync(
            app => app.MapModeratoMcp("/mcp", mcp => mcp.AddModules()),
            builder => builder.Services.AddSingleton<IModuleRegistry>(new NoModules()));

        await using var client = await app.ConnectAsync();

        Assert.Null(client.ServerCapabilities.Tools);
        Assert.Empty(McpCatalog.ToolsOf(app.Services, "/mcp"));
    }

    private sealed class NoModules : IModuleRegistry
    {
        public IReadOnlyList<IModule> Modules => [];
    }
}
