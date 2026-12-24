using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Moderato.Units.Abstractions;

namespace Moderato.AspNetCore.Mcp.Tests;

public sealed class UsingToolsWithPermissions
{
    private static readonly Uri Terms = new("accounts://terms");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_client_sees_only_the_tools_its_permissions_allow()
    {
        await using var app = await TestApp.StartAsync();
        await using var reader = await app.ConnectAsync(Permissions.AccountsRead);
        await using var nobody = await app.ConnectAsync();

        Assert.Equal(["find_accounts"], await ToolsOf(reader));
        Assert.Empty(await ToolsOf(nobody));
    }

    [Fact]
    public async Task A_tool_the_client_does_not_see_refuses_its_call()
    {
        await using var app = await TestApp.StartAsync();
        await using var reader = await app.ConnectAsync(Permissions.AccountsRead);

        var refused = await Assert.ThrowsAsync<McpProtocolException>(
            () => reader.CallToolAsync("close_account", cancellationToken: Cancel).AsTask());

        Assert.Contains("Access forbidden", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_tool_works_for_the_user_and_tenant_of_the_call_over_the_mcp_channel()
    {
        await using var app = await TestApp.StartAsync();
        await using var client = await app.ConnectAsync(Permissions.AccountsRead);

        var answer = await client.CallToolAsync("find_accounts", cancellationToken: Cancel);

        Assert.Equal($"user-1 over mcp in {TestTenants.Acme}", TextOf(answer));
    }

    [Fact]
    public async Task A_resource_has_a_permission_too()
    {
        await using var app = await TestApp.StartAsync();
        await using var reader = await app.ConnectAsync(Permissions.AccountsRead);
        await using var other = await app.ConnectAsync(Permissions.TicketsRead);

        var terms = await reader.ReadResourceAsync(Terms, cancellationToken: Cancel);

        Assert.Equal("# Terms", Assert.IsType<TextResourceContents>(Assert.Single(terms.Contents)).Text);
        Assert.Single(await reader.ListResourcesAsync(cancellationToken: Cancel));
        Assert.Empty(await other.ListResourcesAsync(cancellationToken: Cancel));
        await Assert.ThrowsAsync<McpProtocolException>(
            () => other.ReadResourceAsync(Terms, cancellationToken: Cancel).AsTask());
    }

    [Fact]
    public async Task Who_is_not_signed_in_gets_401()
    {
        await using var app = await TestApp.StartAsync();
        using var client = app.CreateHttpClient(userId: null);

        using var response = await client.PostAsJsonAsync(new Uri("/mcp", UriKind.Relative), new { }, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("core", new[] { "find_accounts" })]
    [InlineData("labs", new string[0])]
    public async Task In_a_unit_the_roles_on_that_unit_decide(string workspace, string[] expected)
    {
        await using var app = await TestApp.StartAsync(
            arrange: builder => builder.Services.AddSingleton<IUnitAccess>(new ReadsCoreOnly()));
        await using var client = await app.ConnectAsync(
            $"http://localhost/w/{workspace}/mcp",
            [Permissions.AccountsRead, Permissions.AccountsClose]);

        Assert.Equal(expected, await ToolsOf(client));
    }

    internal static async Task<IEnumerable<string>> ToolsOf(McpClient client) =>
        (await client.ListToolsAsync(cancellationToken: Cancel)).Select(tool => tool.Name).Order();

    internal static string TextOf(CallToolResult answer) =>
        Assert.IsType<TextContentBlock>(Assert.Single(answer.Content)).Text;

    private sealed class ReadsCoreOnly : IUnitAccess
    {
        public ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken) =>
            ValueTask.FromResult(
                VisibleUnits.Of(TestApp.Units, permission == Permissions.AccountsRead ? [TestApp.Core] : []));
    }
}
