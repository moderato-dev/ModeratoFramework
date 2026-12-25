using Banking.Host;
using Moderato.Testing.Integration.Mcp;

namespace Banking.ConventionTests;

// <snippet:tool-list>
// The names, parameters and descriptions of tools/list, committed: a change shows in the review.
// Write the file: MODERATO_WRITE_MCP_TOOLS=1 dotnet test --project tests/Banking.ConventionTests
public sealed class ListingTheToolsForAiClients(
    BankingHost host
) : IClassFixture<BankingHost>
{
    private McpToolList Tools => McpToolList.Of(host.Services, HostSettings.McpEndpoint);

    [Fact]
    public void The_committed_tool_list_is_the_one_the_host_offers() =>
        Tools.AssertSnapshot(Path.Combine(AppRootLocation.AppRoot(), "src", "Banking.Host", "mcp", "tools.json"));

    // What an AI reads in every conversation: about four characters per token. The app chooses.
    [Fact]
    public void The_tools_stay_within_the_budget() => Tools.AssertBudget(maximumTools: 10, maximumSize: 6_000);
}
// </snippet:tool-list>
