using System.Net;
using System.Text.Json;
using Banking.Domain.Shared.Accounts;
using Banking.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Flows;

[Trait("Category", "slow")]
public sealed class TransferringMoney(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_transfer_moves_the_money_and_reports_its_status_on_the_way()
    {
        using var teller = api.Teller();
        var (from, to) = await AccountsAsync(teller, "Ada Lovelace", balance: 100m);

        var transfer = await StartAsync(teller, from, to, 40m);
        var started = await StatusAsync(teller, transfer);
        await RelayUntilQuietAsync();

        Assert.Equal(("Withdrawing", "Completed"), (started, await StatusAsync(teller, transfer)));
        Assert.Equal((60m, 40m), (await BalanceAsync(teller, from), await BalanceAsync(teller, to)));
    }

    [Fact]
    public async Task A_transfer_the_sending_account_cannot_pay_is_refused_and_moves_nothing()
    {
        using var teller = api.Teller();
        var (from, to) = await AccountsAsync(teller, "Grace Hopper", balance: 30m);

        var transfer = await StartAsync(teller, from, to, 40m);
        await RelayUntilQuietAsync();

        Assert.Equal("Refused", await StatusAsync(teller, transfer));
        Assert.Equal((30m, 0m), (await BalanceAsync(teller, from), await BalanceAsync(teller, to)));
    }

    [Fact]
    public async Task A_transfer_to_an_account_that_closed_meanwhile_is_refunded()
    {
        using var teller = api.Teller();
        var (from, to) = await AccountsAsync(teller, "Barbara Liskov", balance: 100m);

        var transfer = await StartAsync(teller, from, to, 40m);
        using var closed = await teller.PostAsync($"/api/banking/accounts/{to}/close", new { });
        await closed.AssertStatusAsync(HttpStatusCode.NoContent);
        await RelayUntilQuietAsync();

        Assert.Equal("Refunded", await StatusAsync(teller, transfer));
        Assert.Equal((100m, 0m), (await BalanceAsync(teller, from), await BalanceAsync(teller, to)));
    }

    [Fact]
    public async Task The_deadline_of_a_completed_transfer_changes_nothing()
    {
        using var teller = api.Teller();
        var (from, to) = await AccountsAsync(teller, "Edsger Dijkstra", balance: 100m);
        var transfer = await StartAsync(teller, from, to, 40m);
        await RelayUntilQuietAsync();

        await api.Jobs.AdvanceAsync(TimeSpan.FromDays(2), api.Time.Advance, Cancellation);

        Assert.Equal("Completed", await StatusAsync(teller, transfer));
    }

    [Fact]
    public async Task Money_withdrawn_but_answered_after_the_deadline_is_given_back()
    {
        using var teller = api.Teller();
        var (from, to) = await AccountsAsync(teller, "Niklaus Wirth", balance: 100m);
        await RelayUntilQuietAsync();
        var transfer = await StartAsync(teller, from, to, 40m);

        await api.RelayAsync(Cancellation); // withdraws and schedules the deadline; the answer waits in the outbox
        await api.Jobs.AdvanceAsync(TimeSpan.FromDays(2), api.Time.Advance, Cancellation);
        var afterTheDeadline = await StatusAsync(teller, transfer);
        await RelayUntilQuietAsync();

        Assert.Equal(("Expired", "Refunded"), (afterTheDeadline, await StatusAsync(teller, transfer)));
        Assert.Equal((100m, 0m), (await BalanceAsync(teller, from), await BalanceAsync(teller, to)));
    }

    [Fact]
    public async Task A_transfer_to_the_same_account_is_a_validation_problem_on_the_field()
    {
        using var teller = api.Teller();
        var (from, _) = await AccountsAsync(teller, "Alan Turing", balance: 100m);

        using var response = await PostTransferAsync(teller, from, from, 40m);

        await response.AssertValidationProblemAsync("ToAccountId");
    }

    [Fact]
    public async Task A_transfer_to_an_account_that_does_not_exist_is_not_found()
    {
        using var teller = api.Teller();
        var (from, _) = await AccountsAsync(teller, "Donald Knuth", balance: 100m);

        using var response = await PostTransferAsync(teller, from, new AccountId(Guid.CreateVersion7()), 40m);

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "accounts.not-found");
    }

    private static async Task<(AccountId From, AccountId To)> AccountsAsync(
        HttpClient teller,
        string customer,
        decimal balance)
    {
        var customerId = await teller.RegisterCustomerAsync(customer);
        var from = await teller.OpenAccountAsync(customerId, "Daily");
        var to = await teller.OpenAccountAsync(customerId, "Savings");
        await teller.DepositAsync(from, balance);
        return (from, to);
    }

    private static Task<HttpResponseMessage> PostTransferAsync(
        HttpClient teller,
        AccountId from,
        AccountId to,
        decimal amount) =>
        teller.PostAsync(
            "/api/banking/transfers",
            new { fromAccountId = from.Value, toAccountId = to.Value, amount });

    private static async Task<Uri> StartAsync(HttpClient teller, AccountId from, AccountId to, decimal amount)
    {
        using var response = await PostTransferAsync(teller, from, to, amount);
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return response.Headers.Location!;
    }

    private static async Task<string?> StatusAsync(HttpClient teller, Uri transfer) =>
        (await teller.GetJsonAsync(transfer.ToString())).GetProperty("status").GetString();

    private static async Task<decimal> BalanceAsync(HttpClient teller, AccountId accountId)
    {
        JsonElement account = await teller.GetJsonAsync($"/api/banking/accounts/{accountId}");
        return account.GetProperty("balance").GetDecimal();
    }

    // Every step publishes the next request, so one relay pass is one step.
    private async Task RelayUntilQuietAsync()
    {
        while (await api.RelayAsync(Cancellation) > 0)
        {
        }
    }
}
