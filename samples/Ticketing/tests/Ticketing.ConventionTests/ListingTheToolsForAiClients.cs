using Moderato.Testing.Integration.Mcp;
using Ticketing.Host;

namespace Ticketing.ConventionTests;

// What an AI client gets from tools/list, committed: a renamed tool breaks what users approved, so it shows in review.
// Write the file: MODERATO_WRITE_MCP_TOOLS=1 dotnet test --project tests/Ticketing.ConventionTests
public sealed class ListingTheToolsForAiClients(
    AppHost host
) : IClassFixture<AppHost>
{
    private McpToolList Tools => McpToolList.Of(host.Services, HostSettings.McpEndpoint);

    [Fact]
    public void The_committed_tool_list_is_the_one_the_host_offers() =>
        Tools.AssertSnapshot(Path.Combine(AppRootLocation.AppRoot(), "src", "Ticketing.Host", "mcp", "tools.json"));

    // An AI reads them in every conversation: about four characters per token.
    [Fact]
    public void The_tools_stay_within_the_budget() => Tools.AssertBudget(maximumTools: 10, maximumSize: 8_000);
}
