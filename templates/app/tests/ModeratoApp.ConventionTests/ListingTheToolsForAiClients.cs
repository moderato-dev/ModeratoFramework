using Moderato.Testing.Integration.Mcp;
using ModeratoApp.Host;

namespace ModeratoApp.ConventionTests;

// What an AI client gets from tools/list, committed: a renamed tool breaks what users approved, so it shows in review.
// Write the file: MODERATO_WRITE_MCP_TOOLS=1 dotnet test --project tests/ModeratoApp.ConventionTests
public sealed class ListingTheToolsForAiClients(
    AppHost host
) : IClassFixture<AppHost>
{
    private McpToolList Tools => McpToolList.Of(host.Services, HostSettings.McpEndpoint);

    [Fact]
    public void The_committed_tool_list_is_the_one_the_host_offers() =>
        Tools.AssertSnapshot(
            Path.Combine(AppRootLocation.AppRoot(), "src", "ModeratoApp.Host", "mcp", "tools.json"));

    // An AI reads them in every conversation, about four characters per token. The first tool fails here: choose what
    // the app may spend.
    [Fact]
    public void The_tools_stay_within_the_budget() => Tools.AssertBudget(maximumTools: 0, maximumSize: 0);
}
