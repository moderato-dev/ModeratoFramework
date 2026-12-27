using System.Net;
using Banking.Application.Contracts.Accounts.Events;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts;
using Banking.IntegrationTests.Fixtures;
using Moderato.Context;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Accounts;

// <snippet:opening-an-account-integration>
// the fixture gives each class its own migrated database.
[Trait("Category", "slow")]
public sealed class OpeningAnAccount(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // <snippet-hide> the happy path with its Location, a validation problem on the field
    [Fact]
    public async Task A_teller_opens_an_account_and_finds_it_at_its_Location()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Ada Lovelace");

        using var response = await teller.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            new OpenAccountRequest { Name = "Holiday savings" });

        var location = await response.AssertCreatedAsync();
        var account = await teller.GetJsonAsync(location.ToString());
        Assert.Equal(("Holiday savings", customerId.Value, 0m, 1000m, 1L),
            (
                account.GetProperty("name").GetString(),
                account.GetProperty("customerId").GetInt64(),
                account.GetProperty("balance").GetDecimal(),
                account.GetProperty("withdrawalLimit").GetDecimal(),
                account.GetProperty("version").GetInt64()));
    }

    [Fact]
    public async Task A_name_that_is_not_valid_is_a_validation_problem_on_the_field()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Grace Hopper");

        using var response = await teller.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            new OpenAccountRequest { Name = "Savings <b>" });

        await response.AssertValidationProblemAsync("Name");
    }
    // </snippet-hide>

    [Fact]
    public async Task The_maximum_of_open_accounts_is_a_business_rule_translated_for_the_caller()
    {
        using var teller = api.Teller(); // tenant Acme, every permission except read-own
        var customerId = await teller.RegisterCustomerAsync("Margaret Hamilton");
        for (var i = 1; i <= 5; i++)
            await teller.OpenAccountAsync(customerId, $"Account {i}");
        teller.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-BE");

        using var response = await teller.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            new OpenAccountRequest { Name = "Sixth" });

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "accounts.max-reached");
        Assert.Equal((5, 6), (problem.GetParameter<int>("maximum"), problem.GetParameter<int>("actual")));
        Assert.Equal("Een klant kan hoogstens 5 open rekeningen hebben.", problem.Detail);
    }

    // <snippet-hide> blocked customer, other tenant, idempotency, outbox envelope, authorization: the table below
    [Fact]
    public async Task A_blocked_customer_cannot_open_an_account()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Barbara Liskov");
        using (var blocked = await teller.PostAsync($"/api/banking/customers/{customerId}/block", new { }))
            await blocked.AssertStatusAsync(HttpStatusCode.OK);

        using var response = await teller.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            new OpenAccountRequest { Name = "Daily" });

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "customers.blocked");
    }

    [Fact]
    public async Task Another_tenants_customer_does_not_exist()
    {
        using var acme = api.Teller(BankingApi.Acme);
        using var globex = api.Teller(BankingApi.Globex);
        var customerId = await acme.RegisterCustomerAsync("Frances Allen");

        using var response = await globex.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            new OpenAccountRequest { Name = "Daily" });

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "customers.not-found");
    }

    [Fact]
    public async Task The_same_Idempotency_Key_twice_opens_one_account_and_answers_the_same()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Katherine Johnson");
        var request = new OpenAccountRequest { Name = "Once" };

        using var first = await teller.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            request,
            idempotencyKey: "open-once");
        using var second = await teller.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            request,
            idempotencyKey: "open-once");

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.Created), (first.StatusCode, second.StatusCode));
        Assert.Equal(
            await first.Content.ReadAsStringAsync(Cancellation),
            await second.Content.ReadAsStringAsync(Cancellation));
        var accounts = await teller.GetJsonAsync($"/api/banking/customers/{customerId}/accounts");
        Assert.Equal(1, accounts.GetProperty("totalItems").GetInt64());
    }

    [Fact]
    public async Task Opening_publishes_AccountOpened_with_tenant_trace_and_audit_scope()
    {
        using var teller = api.Teller(BankingApi.Globex);
        var customerId = await teller.RegisterCustomerAsync("Annie Easley");

        var accountId = await teller.OpenAccountAsync(customerId, "Published");

        var message = Assert.Single(
            await api.Database.ReadOutboxAsync("banking", AccountOpenedIntegrationEvent.MessageType, Cancellation),
            m => m.Body.GetProperty("accountId").GetGuid() == accountId.Value);
        Assert.Equal(
            ("banking", BankingApi.Globex, "audit.accounts.opened", "teller-1"),
            (
                message.Source,
                message.Headers[ContextHeaders.TenantId],
                message.Headers[ContextHeaders.AuditScopeKey],
                message.Headers[ContextHeaders.UserId]));
        Assert.True(message.Headers.ContainsKey(ContextHeaders.TraceParent));
        Assert.True(message.Body.GetProperty("isFirstAccount").GetBoolean());
    }

    [Fact]
    public async Task Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Hedy Lamarr");
        using var reader = api.Client(BankingApi.Acme, "reader-1", BankingPermissions.AccountsRead);
        using var anonymous = api.CreateAnonymousClient();

        using var forbidden = await reader.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            new OpenAccountRequest { Name = "Daily" });
        using var unauthorized = await anonymous.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            new OpenAccountRequest { Name = "Daily" });

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
    // </snippet-hide>
}
// </snippet:opening-an-account-integration>
