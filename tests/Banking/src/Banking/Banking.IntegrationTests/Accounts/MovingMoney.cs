using System.Net;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Accounts;

[Trait("Category", "slow")]
public sealed class MovingMoney(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_deposit_sent_twice_with_the_same_key_moves_the_money_once()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Ada Lovelace"));

        using var first = await teller.PostAsync(
            $"/api/banking/accounts/{accountId}/deposits",
            new MoneyRequest { Amount = 100m },
            "deposit-1");
        using var retry = await teller.PostAsync(
            $"/api/banking/accounts/{accountId}/deposits",
            new MoneyRequest { Amount = 100m },
            "deposit-1");

        Assert.Equal(
            await first.Content.ReadAsStringAsync(Cancellation),
            await retry.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(
            100m,
            (await teller.GetJsonAsync($"/api/banking/accounts/{accountId}")).GetProperty("balance").GetDecimal());
    }

    [Fact]
    public async Task A_withdrawal_larger_than_the_balance_is_insufficient_funds()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Grace Hopper"));
        await teller.DepositAsync(accountId, 30m);

        using var response = await teller.PostAsync(
            $"/api/banking/accounts/{accountId}/withdrawals",
            new MoneyRequest { Amount = 30.01m });

        var problem = await response.AssertProblemAsync(
            HttpStatusCode.UnprocessableEntity,
            "accounts.insufficient-funds");
        Assert.Equal(
            (30m, 30.01m),
            (problem.GetParameter<decimal>("balance"), problem.GetParameter<decimal>("requested")));
        Assert.Equal("The balance (30 EUR) is lower than the 30.01 EUR you asked for.", problem.Detail);
    }

    [Fact]
    public async Task An_amount_with_fractions_of_a_cent_is_a_validation_problem_on_the_field()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Barbara Liskov"));

        using var response = await teller.PostAsync(
            $"/api/banking/accounts/{accountId}/deposits",
            new MoneyRequest { Amount = 1.005m });

        await response.AssertValidationProblemAsync("Amount");
    }

    [Fact]
    public async Task An_account_closes_only_when_it_is_empty()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Frances Allen"));
        await teller.DepositAsync(accountId, 12.5m);

        using var refused = await teller.PostAsync($"/api/banking/accounts/{accountId}/close", new { });
        using (var withdrawn = await teller.PostAsync(
            $"/api/banking/accounts/{accountId}/withdrawals",
            new MoneyRequest { Amount = 12.5m }))
            await withdrawn.AssertStatusAsync(HttpStatusCode.OK);
        using var closed = await teller.PostAsync($"/api/banking/accounts/{accountId}/close", new { });

        await refused.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "accounts.not-empty");
        await closed.AssertStatusAsync(HttpStatusCode.OK);
        Assert.True((await closed.ReadJsonAsync()).GetProperty("isClosed").GetBoolean());
    }

    [Fact]
    public async Task A_deposit_into_a_closed_account_is_a_conflict_with_its_state()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Jean Sammet"));
        using (var closed = await teller.PostAsync($"/api/banking/accounts/{accountId}/close", new { }))
            await closed.AssertStatusAsync(HttpStatusCode.OK);

        using var response = await teller.PostAsync(
            $"/api/banking/accounts/{accountId}/deposits",
            new MoneyRequest { Amount = 10m });

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "accounts.closed");
    }
}
