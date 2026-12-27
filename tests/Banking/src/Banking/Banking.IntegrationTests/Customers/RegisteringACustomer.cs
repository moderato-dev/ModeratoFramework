using System.Net;
using Banking.Application.Contracts.Customers.Queries;
using Banking.Application.Contracts.Customers.Requests;
using Banking.Application.Contracts.Customers.Responses;
using Banking.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Customers;

[Trait("Category", "slow")]
public sealed class RegisteringACustomer(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_customer_is_registered_after_the_screening_with_an_idempotency_key_on_the_outbound_call()
    {
        using var teller = api.Teller();
        var before = api.Sanctions.Requests;

        using var response = await teller.PostAsync(
            "/api/banking/customers",
            new RegisterCustomerRequest { Name = "Ada Lovelace" });

        var location = await response.AssertCreatedAsync();
        var customer = await teller.GetJsonAsync(location.ToString());
        Assert.Equal(
            ("Ada Lovelace", false),
            (customer.GetProperty("name").GetString(), customer.GetProperty("isBlocked").GetBoolean()));
        Assert.Equal(before + 1, api.Sanctions.Requests);
        Assert.True(api.Sanctions.IsIdempotencyKeySent);
    }

    [Fact]
    public async Task A_listed_name_is_refused_without_saying_why()
    {
        using var teller = api.Teller();

        using var response = await teller.PostAsync(
            "/api/banking/customers",
            new RegisterCustomerRequest { Name = $"{FakeSanctionsService.ListedMarker} Person" });

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "customers.sanctioned");
        Assert.Equal("This customer cannot be registered.", problem.Detail);
    }

    [Fact]
    public async Task When_the_screening_fails_the_caller_gets_a_generic_500_with_a_trace_id_and_no_details()
    {
        using var teller = api.Teller();
        api.Sanctions.IsDown = true;
        try
        {
            using var response = await teller.PostAsync(
                "/api/banking/customers",
                new RegisterCustomerRequest { Name = "Grace Hopper" });

            var problem = await response.AssertProblemAsync(HttpStatusCode.InternalServerError);
            Assert.False(string.IsNullOrEmpty(problem.GetTraceId()));
            Assert.DoesNotContain(
                "sanctions-db-01",
                await response.Content.ReadAsStringAsync(Cancellation),
                StringComparison.Ordinal);
        }
        finally
        {
            api.Sanctions.IsDown = false;
        }
    }

    [Fact]
    public async Task A_customers_name_is_audited_without_its_value()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Joan Clarke", onlineBankingUserId: "joan");

        var created = Assert.Single(
            await BankingDatabase.ReadAuditTrailAsync(api.Database, customerId.ToString()),
            r => r.EntityType == "customer");
        Assert.Equal(("created", "audit.customers.registered"), (created.Action, created.ScopeKey));
        Assert.DoesNotContain("Joan Clarke", created.Changes.GetRawText(), StringComparison.Ordinal);
        Assert.Contains(created.Changes.EnumerateArray(), c => c.GetProperty("field").GetString() == "name");
    }

    [Fact]
    public async Task The_eligible_customers_lookup_pages_by_name_and_leaves_out_blocked_and_full_customers()
    {
        using var teller = api.Teller();
        var full = await teller.RegisterCustomerAsync("Lookup Ceres");
        for (var i = 1; i <= 5; i++)
            await teller.OpenAccountAsync(full, $"Account {i}");
        var blocked = await teller.RegisterCustomerAsync("Lookup Pallas");
        using (var block = await teller.PostAsync($"/api/banking/customers/{blocked}/block", new { }))
            await block.AssertStatusAsync(HttpStatusCode.OK);
        foreach (var name in new[] { "Lookup Vesta", "Lookup Juno", "Lookup Hygiea" })
            await teller.RegisterCustomerAsync(name);

        using var response = await teller.QueryAsJsonAsync(
            new Uri("/api/banking/customers/eligible-for-account", UriKind.Relative),
            new EligibleCustomersQuery { Search = "Lookup", Page = 1, PageSize = 2 },
            Cancellation);

        var page = await response.ReadPageAsync<CustomerLookupItem>(BankingJson.Options, Cancellation);
        Assert.Equal((3L, 2), (page.TotalItems, page.TotalPages));
        Assert.Equal(["Lookup Hygiea", "Lookup Juno"], page.Items.Select(c => c.Name));
    }
}
