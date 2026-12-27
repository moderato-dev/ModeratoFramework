using Banking.Application.Contracts.Accounts.Responses;
using Banking.Application.Contracts;
using Banking.IntegrationTests.Fixtures;
using ModelContextProtocol.Client;
using Moderato.Contracts;
using Moderato.Testing.Integration.Mcp;

namespace Banking.IntegrationTests.Accounts;

// <snippet:account-tools-integration>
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
// </snippet:account-tools-integration>
