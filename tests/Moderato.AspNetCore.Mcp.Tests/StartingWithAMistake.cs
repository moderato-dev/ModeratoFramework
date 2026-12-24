using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Moderato.Contracts;
using Moderato.Modularity;

namespace Moderato.AspNetCore.Mcp.Tests;

public sealed class StartingWithAMistake
{
    [Fact]
    public async Task A_tool_that_does_not_say_who_may_call_it_stops_the_start() =>
        await FailsAsync<OtherModule<ToolForAnyone>>("ToolForAnyone.Open does not say who may use it");

    [Fact]
    public async Task A_permission_no_module_declares_stops_the_start() =>
        await FailsAsync<OtherModule<ToolWithATypo>>("'other.unknown', which no module declares");

    [Fact]
    public async Task Two_tools_with_one_name_on_one_endpoint_stop_the_start() =>
        await FailsAsync<OtherModule<SameName>>("'find_accounts' of module 'other' is already on this MCP endpoint");

    [Fact]
    public async Task A_class_without_tools_stops_the_start() =>
        await FailsAsync<OtherModule<NoTools>>("NoTools has no method with [McpServerTool]");

    [Fact]
    public async Task A_tool_that_answers_with_a_whole_list_stops_the_start() =>
        await FailsAsync<OtherModule<WholeList>>("WholeList.Find answers with a list: return PagedResult<T>");

    [Fact]
    public async Task A_page_the_client_cannot_choose_stops_the_start() =>
        await FailsAsync<OtherModule<OnlyTheFirstPage>>("take a PageRequest");

    [Fact]
    public async Task An_endpoint_without_tools_stops_the_start() =>
        await FailsAsync("The MCP endpoint '/mcp' offers nothing", app => app.MapModeratoMcp("/mcp", _ => { }));

    [Fact]
    public async Task A_name_the_module_does_not_have_stops_the_start() =>
        await FailsAsync(
            "Module 'support' has no tool or resource 'find_ticket', only: find_tickets.",
            app => app.MapModeratoMcp("/mcp", mcp => mcp.AddModule<SupportModule>("find_ticket")));

    [Fact]
    public async Task A_module_that_is_not_installed_stops_the_start() =>
        await FailsAsync(
            "is not installed",
            app => app.MapModeratoMcp("/mcp", mcp => mcp.AddModule<OtherModule<NoTools>>()));

    [Fact]
    public async Task A_tool_registered_for_the_whole_app_stops_the_start() =>
        await FailsAsync(
            "name it in a module (IModuleWithMcp)",
            arrange: builder => builder.AddModeratoMcp().WithTools<TicketTools>());

    [Fact]
    public async Task Mapping_without_the_line_that_adds_mcp_names_that_line()
    {
        await using var app = WebApplication.CreateSlimBuilder().Build();

        var error = Assert.Throws<InvalidOperationException>(
            () => app.MapModeratoMcp("/mcp", mcp => mcp.AddModules()));

        Assert.Contains("builder.AddModeratoMcp()", error.Message, StringComparison.Ordinal);
    }

    private static Task FailsAsync<TModule>(string message)
        where TModule : class, IModule, new() =>
        FailsAsync(message, arrange: builder => builder.AddModule<TModule>());

    private static async Task FailsAsync(
        string message,
        Action<WebApplication>? map = null,
        Action<WebApplicationBuilder>? arrange = null)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => TestApp.StartAsync(map, arrange));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    private sealed class OtherModule<TTools> : IModule, IModuleWithMcp
        where TTools : class
    {
        public string Name => "other";

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<TTools>();
    }
}

public sealed class ToolForAnyone
{
    [McpServerTool]
    public static string Open() => "open";
}

public sealed class ToolWithATypo
{
    [McpServerTool]
    [Authorize(Policy = "other.unknown")]
    public static string Open() => "open";
}

public sealed class SameName
{
    [McpServerTool]
    [Authorize(Policy = Permissions.AccountsRead)]
    public static string FindAccounts() => "accounts";
}

public sealed class NoTools;

public sealed class WholeList
{
    [McpServerTool]
    [Authorize(Policy = Permissions.AccountsRead)]
    public static IReadOnlyList<int> Find() => [1, 2];
}

public sealed class OnlyTheFirstPage
{
    [McpServerTool]
    [Authorize(Policy = Permissions.AccountsRead)]
    public static PagedResult<int> Find() => PagedResult.Create([1, 2], page: 1, pageSize: 2, totalItems: 9);
}
