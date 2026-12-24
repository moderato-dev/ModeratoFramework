using System.Net;
using Banking.Application.Accounts;
using Banking.Application.Contracts;
using Banking.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Accounts;

[Trait("Category", "slow")]
public sealed class ReadingAnAccount(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_version_is_the_ETag_and_a_matching_If_None_Match_is_304_without_a_body()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Ada Lovelace"));
        using var first = await teller.GetAsync(
            new Uri($"/api/banking/accounts/{accountId}", UriKind.Relative),
            Cancellation);
        var etag = first.AssertETag();

        using var second = await teller.SendAsync(
            HttpMethod.Get,
            $"/api/banking/accounts/{accountId}",
            configure: request => request.WithIfNoneMatch(etag));

        Assert.Equal(
            ("\"1\"", HttpStatusCode.NotModified, string.Empty),
            (etag.Tag, second.StatusCode, await second.Content.ReadAsStringAsync(Cancellation)));
    }

    [Fact]
    public async Task HEAD_answers_the_ETag_without_a_body()
    {
        using var teller = api.Teller();
        var accountId = await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Grace Hopper"));

        using var response = await teller.SendAsync(HttpMethod.Head, $"/api/banking/accounts/{accountId}");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(
            ("\"1\"", 0),
            (response.AssertETag().Tag, (await response.Content.ReadAsByteArrayAsync(Cancellation)).Length));
    }

    [Fact]
    public async Task A_holder_reads_their_own_account_and_not_someone_elses()
    {
        using var teller = api.Teller();
        var own = await teller.OpenAccountAsync(
            await teller.RegisterCustomerAsync("Joan Clarke", onlineBankingUserId: "joan"));
        var other = await teller.OpenAccountAsync(
            await teller.RegisterCustomerAsync("Alan Turing", onlineBankingUserId: "alan"));
        using var joan = api.Client(BankingApi.Acme, "joan", BankingPermissions.AccountsReadOwn);

        using var mine = await joan.GetAsync(new Uri($"/api/banking/accounts/{own}", UriKind.Relative), Cancellation);
        using var theirs = await joan.GetAsync(
            new Uri($"/api/banking/accounts/{other}", UriKind.Relative),
            Cancellation);

        await mine.AssertStatusAsync(HttpStatusCode.OK);
        await theirs.AssertProblemAsync(HttpStatusCode.NotFound, "accounts.not-found");   // existence is not revealed
    }

    [Fact]
    public async Task A_holder_reads_their_own_account_in_a_message_or_job_as_over_http()
    {
        using var teller = api.Teller();
        var own = await teller.OpenAccountAsync(
            await teller.RegisterCustomerAsync("Mary Kenneth Keller", onlineBankingUserId: "mary"));
        var other = await teller.OpenAccountAsync(
            await teller.RegisterCustomerAsync("John Backus", onlineBankingUserId: "john"));

        var found = await api.InTenantAsync(BankingApi.Acme, async scope =>
        {
            using var restored = scope.GetRequiredService<IContextPropagator>()
                .Restore(new Dictionary<string, string> { [ContextHeaders.UserId] = "mary" }, scope);
            var handler = scope.GetRequiredService<GetAccountHandler>();
            return (Mine: (await handler.HandleAsync(own, Cancellation)).IsSuccess,
                Theirs: (await handler.HandleAsync(other, Cancellation)).IsSuccess);
        });

        Assert.Equal((true, false), found);
    }

    [Fact]
    public async Task Another_tenants_account_does_not_exist()
    {
        using var acme = api.Teller(BankingApi.Acme);
        using var globex = api.Teller(BankingApi.Globex);
        var accountId = await acme.OpenAccountAsync(await acme.RegisterCustomerAsync("Frances Allen"));

        using var response = await globex.GetAsync(
            new Uri($"/api/banking/accounts/{accountId}", UriKind.Relative),
            Cancellation);

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "accounts.not-found");
    }

    [Fact]
    public async Task A_customers_accounts_are_listed_a_page_at_a_time_oldest_first()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Radia Perlman");
        for (var i = 1; i <= 3; i++)
        {
            await teller.OpenAccountAsync(customerId, $"Account {i}");
            api.Time.Advance(TimeSpan.FromSeconds(1));
        }

        using var response = await teller.GetAsync(
            new Uri($"/api/banking/customers/{customerId}/accounts?page=2&pageSize=2", UriKind.Relative),
            Cancellation);

        var page = await response.ReadPageAsync<Banking.Application.Contracts.Accounts.AccountListItem>(
            BankingJson.Options,
            Cancellation);
        Assert.Equal((3L, 2, "Account 3"), (page.TotalItems, page.TotalPages, Assert.Single(page.Items).Name));
    }

    [Fact]
    public async Task A_customers_accounts_are_sorted_on_the_column_and_in_the_direction_asked_for()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Barbara Liskov");
        foreach (var name in new[] { "First", "Second" })
        {
            await teller.OpenAccountAsync(customerId, name);
            api.Time.Advance(TimeSpan.FromSeconds(1));
        }

        using var response = await teller.GetAsync(
            new Uri(
                $"/api/banking/customers/{customerId}/accounts?sort=OpenedAt&direction=Descending",
                UriKind.Relative),
            Cancellation);

        var page = await response.ReadPageAsync<Banking.Application.Contracts.Accounts.AccountListItem>(
            BankingJson.Options,
            Cancellation);
        Assert.Equal(["Second", "First"], page.Items.Select(a => a.Name));
    }
}
