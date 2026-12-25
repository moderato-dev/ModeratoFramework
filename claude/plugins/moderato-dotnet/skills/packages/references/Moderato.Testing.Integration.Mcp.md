# Moderato.Testing.Integration.Mcp

Tests of the tools for AI clients ([Moderato.AspNetCore.Mcp](Moderato.AspNetCore.Mcp.md)): the client of the official SDK against the app in memory, and the list of tools as a committed contract. Only in an app with MCP.

## Install
1. `<PackageReference Include="Moderato.Testing.Integration.Mcp" />` in `<M>.IntegrationTests` and `<App>.ConventionTests`.
2. Module fixture: `.WithMcp()` on the `ModuleHostBuilder` (`using Moderato.Testing.Integration.Mcp;`): its tools on `/mcp`. An app's fixture (`ApiFixture<Program>`) needs nothing: `Program` maps the endpoints.

## Use
<!-- snippet: account-tools-integration -->
```csharp
// Banking.IntegrationTests/Accounts/UsingAccountsFromAnAiClient.cs
[Trait("Category", "slow")]
public sealed class UsingAccountsFromAnAiClient(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_AI_client_opens_an_account_and_finds_it()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Ada Lovelace");
        await using var ai = await ConnectAsync(BankingPermissions.AccountsOpen, BankingPermissions.AccountsRead);

        var opened = await ai.CallToolAsync(
            "open_account",
            new Dictionary<string, object?>
            {
                ["customerId"] = customerId.Value,
                ["request"] = new { name = "Holiday savings" },
            },
            cancellationToken: Cancellation);
        var found = await ai.CallToolAsync(
            "find_accounts",
            new Dictionary<string, object?> { ["customerId"] = customerId.Value, ["query"] = new { page = 1 } },
            cancellationToken: Cancellation);

        var accountId = opened.AssertAnswer<OpenAccountResponse>().AccountId;
        var account = Assert.Single(found.AssertAnswer<PagedResult<AccountListItem>>().Items);
        Assert.Equal((accountId, "Holiday savings"), (account.AccountId, account.Name));
    }

    [Fact]
    public async Task An_error_of_the_use_case_reaches_the_AI_with_its_code()
    {
        await using var ai = await ConnectAsync(BankingPermissions.AccountsOpen);

        var answer = await ai.CallToolAsync(
            "open_account",
            new Dictionary<string, object?> { ["customerId"] = 999_999, ["request"] = new { name = "Savings" } },
            cancellationToken: Cancellation);

        answer.AssertError("customers.not-found");
    }

    [Fact]
    public async Task Who_may_only_read_cannot_open_an_account()
    {
        await using var ai = await ConnectAsync(BankingPermissions.AccountsRead);

        await ai.AssertRefusedAsync("open_account", Cancellation);
    }

    private Task<McpClient> ConnectAsync(params string[] permissions) =>
        api.Client(BankingApi.Acme, "teller-1", permissions)
            .ConnectMcpAsync(McpTestClientExtensions.ModuleEndpoint, Cancellation);
}
```

- `CreateClientAs(user => …)` signs in as for HTTP tests, also with the authorization server in the host: no token needed. The path of the tenant: `ConnectMcpAsync("/t/acme/mcp", ct)`.
- Without a user: `ConnectMcpAsync` throws `HttpRequestException` with status 401.
- Per tool: the answer, one error of the use case, the permission. The rules of the use case are tested once, over HTTP.

|Assertion|Fails unless|
|-|-|
|`answer.AssertAnswer<T>()`|The tool succeeded; returns the value|
|`answer.AssertError(code, field?)`|It answered with this error, about this argument (`request.name`) or, without one, the call|
|`client.AssertRefusedAsync(tool, ct)`|The tool is hidden and its call refused|

## The list of tools
In `<App>.ConventionTests`, per endpoint:
<!-- snippet: tool-list -->
```csharp
// Banking.ConventionTests/ListingTheToolsForAiClients.cs — The names, parameters and descriptions of tools/list, committed: a change shows in the review. Write the file: MODERATO_WRITE_MCP_TOOLS=1 dotnet test --project tests/Banking.ConventionTests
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
```

- The file has what a client gets from `tools/list`, whatever the permissions: name, description, parameters, answer, annotations. A renamed tool breaks what users approved in their AI product and what their skills call, so it shows in the review.
- `Size`: characters of names, descriptions and parameters, about four per token. No default budget: choose what a conversation may cost.
- One use case per tool, its permission and paging: `ToolsAreThinAdapters()` of [Moderato.Testing.Architecture](Moderato.Testing.Architecture.md).

## Rules
- [Testing skill](../../dotnet-testing/SKILL.md) · ADR-0067
