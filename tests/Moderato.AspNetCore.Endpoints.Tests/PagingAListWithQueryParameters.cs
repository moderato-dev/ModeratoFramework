using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;
using Moderato.Contracts;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// <c>GET</c> with <c>[AsParameters]</c> on a <c>PageRequest</c> query: ASP.NET Core binds an absent value as 0 (the
/// initializer is lost); module endpoints get the contract's defaults instead.
/// </summary>
public sealed class PagingAListWithQueryParameters : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync(map: app =>
        {
            app.MapGet("/plain", ([AsParameters] EligibleCustomersQuery query) => query).WithPageDefaults();
            app.MapGet("/accounts", ([AsParameters] AccountsQuery query) => query).WithPageDefaults();
        });
        _client = _app.ClientWith();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Absent_page_and_page_size_take_the_contract_defaults()
    {
        var query = await GetAsync("/api/banking/customers");

        Assert.Equal(1, query.Page);
        Assert.Equal(25, query.PageSize);
    }

    [Fact]
    public async Task Given_values_are_kept()
    {
        var query = await GetAsync("/api/banking/customers?page=3&pageSize=10&search=jans");

        Assert.Equal(new EligibleCustomersQuery { Page = 3, PageSize = 10, Search = "jans" }, query);
    }

    [Fact]
    public async Task Endpoints_outside_modules_opt_in_with_WithPageDefaults()
    {
        var query = await GetAsync("/plain?pageSize=5");

        Assert.Equal(1, query.Page);
        Assert.Equal(5, query.PageSize);
    }

    [Fact]
    public async Task An_absent_filter_without_an_initializer_takes_its_default_instead_of_failing_the_binding()
    {
        using var response = await _client.GetAsync(
            new Uri("/accounts?pageSize=5", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(System.Net.HttpStatusCode.OK);
        Assert.Equal(
            new AccountsQuery { PageSize = 5 },
            await response.Content.ReadFromJsonAsync<AccountsQuery>(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("?direction=Descending", SortDirection.Descending)]
    [InlineData("?direction=Ascending", SortDirection.Ascending)]
    [InlineData("", SortDirection.Ascending)]
    public async Task A_sort_direction_binds_by_its_name_and_is_ascending_when_absent(
        string queryString,
        SortDirection expected)
    {
        using var response = await _client.GetAsync(
            new Uri($"/accounts{queryString}", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(System.Net.HttpStatusCode.OK);
        var query = await response.Content.ReadFromJsonAsync<AccountsQuery>(TestContext.Current.CancellationToken);
        Assert.Equal(expected, query!.Direction);
    }

    private async Task<EligibleCustomersQuery> GetAsync(string uri)
    {
        using var response = await _client.GetAsync(
            new Uri(uri, UriKind.Relative),
            TestContext.Current.CancellationToken);
        await response.AssertStatusAsync(System.Net.HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<EligibleCustomersQuery>(
            TestContext.Current.CancellationToken))!;
    }
}
