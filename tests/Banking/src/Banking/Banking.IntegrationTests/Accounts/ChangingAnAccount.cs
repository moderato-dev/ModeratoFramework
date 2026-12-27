using System.Net;
using System.Net.Http.Headers;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Accounts;

[Trait("Category", "slow")]
public sealed class ChangingAnAccount(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Renaming_with_the_current_version_in_If_Match_returns_the_new_version_as_ETag()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Ada Lovelace"), "Savings");

        using var response = await RenameAsync(teller, accountId.ToString(), "Rainy day", version: 1);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(
            ("\"2\"", "Rainy day"),
            (response.AssertETag().Tag, (await response.ReadJsonAsync()).GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Renaming_with_a_stale_version_is_412_and_without_If_Match_428()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Grace Hopper"));
        await teller.DepositAsync(accountId, 10m);   // version 2

        using var stale = await RenameAsync(teller, accountId.ToString(), "Stale", version: 1);
        using var missing = await teller.SendAsync(
            HttpMethod.Put,
            $"/api/banking/accounts/{accountId}",
            new RenameAccountRequest { Name = "No version" });

        var problem = await stale.AssertProblemAsync(HttpStatusCode.PreconditionFailed, "concurrency.stale-version");
        Assert.Equal((1L, 2L), (problem.GetParameter<long>("expected"), problem.GetParameter<long>("actual")));
        await missing.AssertProblemAsync(HttpStatusCode.PreconditionRequired, "precondition.if-match-required");
    }

    [Fact]
    public async Task A_change_saved_by_someone_else_between_load_and_save_is_a_409_conflict()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Barbara Liskov"));
        api.ConcurrentWrites.Before(accountId);

        using var response = await teller.PostAsync(
            $"/api/banking/accounts/{accountId}/deposits",
            new MoneyRequest { Amount = 5m });

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "concurrency.conflict");
        var account = await teller.GetJsonAsync($"/api/banking/accounts/{accountId}");
        Assert.Equal(0.01m, account.GetProperty("balance").GetDecimal());   // only the other writer's change
    }

    [Fact]
    public async Task A_patch_tests_the_values_it_replaces_and_changes_the_settings()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Frances Allen"), "Checking");

        using var response = await teller.PatchAsync($"/api/banking/accounts/{accountId}", """
            [{"op":"test","path":"/name","value":"Checking"},{"op":"replace","path":"/name","value":"Savings"},
             {"op":"test","path":"/withdrawalLimit","value":1000},{"op":"replace","path":"/withdrawalLimit","value":250}]
            """);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        var account = await response.ReadJsonAsync();
        Assert.Equal(
            ("Savings", 250m),
            (account.GetProperty("name").GetString(), account.GetProperty("withdrawalLimit").GetDecimal()));
    }

    [Fact]
    public async Task A_failing_test_in_the_patch_is_a_409_naming_the_field_and_changes_nothing()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Annie Easley"), "Checking");

        using var response = await teller.PatchAsync($"/api/banking/accounts/{accountId}", """
            [{"op":"test","path":"/name","value":"Something else"},{"op":"replace","path":"/name","value":"Savings"}]
            """);

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "patch.conflict");
        Assert.Equal(
            "Checking",
            (await teller.GetJsonAsync($"/api/banking/accounts/{accountId}")).GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_patched_value_the_domain_refuses_is_422()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Hedy Lamarr"));

        using var response = await teller.PatchAsync($"/api/banking/accounts/{accountId}", """
            [{"op":"test","path":"/withdrawalLimit","value":1000},{"op":"replace","path":"/withdrawalLimit","value":50000}]
            """);

        var problem = await response.AssertProblemAsync(
            HttpStatusCode.UnprocessableEntity,
            "accounts.withdrawal-limit-invalid");
        Assert.Equal(10_000m, problem.GetParameter<decimal>("maximum"));
    }

    [Fact]
    public async Task A_rename_is_audited_in_its_scope_with_the_old_and_the_new_name()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(
            await teller.RegisterCustomerAsync("Katherine Johnson"),
            "Savings");
        using (var renamed = await RenameAsync(teller, accountId.ToString(), "Moon fund", version: 1))
            await renamed.AssertStatusAsync(HttpStatusCode.OK);

        var trail = await BankingDatabase.ReadAuditTrailAsync(api.Database, accountId.ToString());
        var rename = Assert.Single(trail, r => r.ScopeKey == "audit.accounts.renamed");
        Assert.Equal(
            ("account", "changed", "teller-1", BankingApi.Acme),
            (rename.EntityType, rename.Action, rename.UserId, rename.TenantId));
        Assert.Contains("Moon fund", rename.ScopeParameters.GetRawText(), StringComparison.Ordinal);
        var change = Assert.Single(rename.Changes.EnumerateArray(), c => c.GetProperty("field").GetString() == "name");
        Assert.Contains("Savings", change.GetRawText(), StringComparison.Ordinal);
        Assert.Contains("Moon fund", change.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            rename.Changes.EnumerateArray(),
            c => c.GetProperty("field").GetString() == "version");
        Assert.Single(trail, r => r.ScopeKey == "audit.accounts.opened" && r.Action == "created");
    }

    private static Task<HttpResponseMessage> RenameAsync(
        HttpClient client,
        string accountId,
        string name,
        long version) =>
        client.SendAsync(HttpMethod.Put, $"/api/banking/accounts/{accountId}", new RenameAccountRequest { Name = name },
            request => request.WithIfMatch(new EntityTagHeaderValue($"\"{version}\"")));
}
