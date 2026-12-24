using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.OpenApi;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// OpenAPI 3.2 has a <c>query</c> operation; paging query parameters are optional with the contract's defaults.
/// </summary>
public sealed class DocumentingQueriesAndPaging : IAsyncLifetime
{
    private WebApplication _app = null!;
    private OpenApiDocument _document = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync();
        _document = await _app.DocumentAsync();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task The_document_is_OpenAPI_3_2()
    {
        using var json = JsonDocument.Parse(
            await OpenApiDocuments.GetJsonAsync(
                _app.Services,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("3.2.0", json.RootElement.GetProperty("openapi").GetString());
    }

    [Fact]
    public async Task A_QUERY_endpoint_is_a_query_operation_with_its_body()
    {
        using var json = JsonDocument.Parse(
            await OpenApiDocuments.GetJsonAsync(
                _app.Services,
                cancellationToken: TestContext.Current.CancellationToken));

        var query = json.RootElement.GetProperty("paths").GetProperty(
            "/api/banking/customers/eligible-for-account").GetProperty("query");
        Assert.Equal(
            "#/components/schemas/EligibleCustomersQuery",
            query.GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty(
                "schema").GetProperty("$ref").GetString());
    }

    [Theory]
    [InlineData("Page", 1)]
    [InlineData("PageSize", 25)]
    public void A_paging_query_parameter_is_optional_with_the_contract_default(string name, int expected)
    {
        var parameter = _document.Operation("/api/banking/customers", "GET").Parameter(name);

        Assert.False(parameter.Required);
        Assert.Equal(expected, parameter.Schema!.Default?.GetValue<int>());
    }

    [Fact]
    public void A_sort_direction_is_optional_and_documented_by_name()
    {
        Assert.False(_document.Operation("/api/banking/customers", "GET").Parameter("Direction").Required);
        Assert.Equal(
            ["Ascending", "Descending"],
            _document.Component("SortDirection").Enum!.Select(value => value!.GetValue<string>()));
    }

    [Fact]
    public void A_query_parameter_gets_the_example_and_description_of_its_property()
    {
        var search = _document.Operation("/api/banking/customers", "GET").Parameter("Search");

        Assert.Equal("jans", search.Example?.GetValue<string>());
        Assert.Equal("Part of the customer name.", search.Description);
    }

    [Fact]
    public void Every_property_of_a_page_is_required_because_a_response_always_has_it() =>
        Assert.Equal(
            ["items", "page", "pageSize", "totalItems", "totalPages"],
            _document.Component("PagedResultOfCustomerLookupItem").Required!.Order(StringComparer.Ordinal));
}
