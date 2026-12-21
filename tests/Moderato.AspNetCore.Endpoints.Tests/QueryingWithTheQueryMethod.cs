using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// <c>MapQuery</c>: complex searches use HTTP <c>QUERY</c> with a JSON body instead of <c>POST /search</c>.
/// </summary>
public sealed class QueryingWithTheQueryMethod : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync();
        _client = _app.ClientWith();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task The_body_is_the_query()
    {
        using var response = await _client.QueryAsJsonAsync(
            Eligible,
            new EligibleCustomersQuery { Search = "jans", Page = 2, PageSize = 10 },
            TestContext.Current.CancellationToken);

        var page = await response.ReadPageAsync<string>(TestContext.Current.CancellationToken);
        Assert.Equal(["jans"], page.Items);
        Assert.Equal(2, page.Page);
        Assert.Equal(10, page.PageSize);
    }

    [Fact]
    public async Task Omitted_paging_takes_the_contract_defaults()
    {
        using var response = await _client.QueryAsJsonAsync(
            Eligible,
            new { search = "jans" },
            TestContext.Current.CancellationToken);

        var page = await response.ReadPageAsync<string>(TestContext.Current.CancellationToken);
        Assert.Equal(1, page.Page);
        Assert.Equal(25, page.PageSize);
    }

    [Fact]
    public async Task Another_method_on_the_route_is_not_allowed()
    {
        using var response = await _client.DeleteAsync(Eligible, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public void The_endpoint_is_mapped_on_the_native_QUERY_method()
    {
        var methods = _app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.RawText == "/api/banking/customers/eligible-for-account")
            .Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods;

        Assert.Equal([HttpMethods.Query], methods);
        Assert.True(HttpMethods.IsQuery(methods.Single()));
    }

    private static Uri Eligible { get; } = new("/api/banking/customers/eligible-for-account", UriKind.Relative);
}
