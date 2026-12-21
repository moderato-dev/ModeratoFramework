using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;
using Moderato.Contracts;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// The endpoint list the architecture convention tests read (<c>ApiConventions.ListEndpointsReturnPagedResult</c>).
/// </summary>
public sealed class DescribingEndpoints : IAsyncLifetime
{
    private WebApplication _app = null!;

    public async ValueTask InitializeAsync() =>
        _app = await BankingApi.StartAsync(map: app =>
        {
            app.MapMethods("/status", [HttpMethods.Get, HttpMethods.Head], () => TypedResults.Ok("up")).WithName(
                "Status");
            app.MapGet("/hidden", () => TypedResults.Ok()).ExcludeFromDescription();
        });

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public void Describes_name_method_route_response_and_module() =>
        Assert.Equal(
            new EndpointInfo(
                "GetCustomer",
                "GET",
                "/api/banking/customers/{customerId}",
                typeof(CustomerResponse),
                IsList: false,
                Module: "banking"),
            Describe("GetCustomer").Single());

    [Fact]
    public void An_endpoint_that_takes_a_page_request_is_a_list()
    {
        Assert.True(Describe("EligibleCustomersForAccount").Single().IsList);
        Assert.Equal(typeof(PagedResult<string>), Describe("EligibleCustomersForAccount").Single().ResponseType);
        Assert.Equal(HttpMethods.Query, Describe("EligibleCustomersForAccount").Single().HttpMethod);
    }

    [Fact]
    public void A_paged_endpoint_that_returns_no_page_is_still_a_list() =>
        Assert.True(Describe("ListCustomers").Single().IsList);

    [Fact]
    public void A_bare_collection_is_reported_as_its_type() =>
        Assert.Equal(typeof(string[]), Describe("CustomerNames").Single().ResponseType);

    [Fact]
    public void An_endpoint_with_two_methods_is_described_per_method() =>
        Assert.Equal(
            ["GET", "HEAD"],
            Describe("Status").Select(endpoint => endpoint.HttpMethod).Order(StringComparer.Ordinal));

    [Fact]
    public void Endpoints_outside_a_module_have_no_module() =>
        Assert.Null(Describe("Status").First().Module);

    [Fact]
    public void Endpoints_excluded_from_the_description_are_left_out() =>
        Assert.DoesNotContain(EndpointCatalog.Describe(_app.Services), endpoint => endpoint.Route == "/hidden");

    private IEnumerable<EndpointInfo> Describe(string name) =>
        EndpointCatalog.Describe(_app.Services).Where(endpoint => endpoint.Name == name);
}
