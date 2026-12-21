using Moderato.Contracts;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class ListEndpointsAndPaging
{
    [Fact]
    public void Endpoints_returning_a_paged_result_or_a_single_item_conform() =>
        ApiConventions.ListEndpointsReturnPagedResult(
        [
            new EndpointDescriptor("ListAccounts", "GET", "/accounts", typeof(PagedResult<string>), IsList: true),
            new EndpointDescriptor("GetAccount", "GET", "/accounts/{id}", typeof(string)),
            new EndpointDescriptor("Download", "GET", "/statement", typeof(byte[])),
            new EndpointDescriptor("Delete", "DELETE", "/accounts/{id}", null),
        ]);

    [Fact]
    public void Endpoints_returning_a_bare_collection_are_listed()
    {
        var message = Violations(
        [
            new EndpointDescriptor("ListArray", "GET", "/a", typeof(string[])),
            new EndpointDescriptor("ListList", "GET", "/b", typeof(List<int>)),
            new EndpointDescriptor("ListReadOnly", "QUERY", "/c", typeof(IReadOnlyList<int>)),
            new EndpointDescriptor("Fine", "GET", "/d", typeof(PagedResult<int>)),
        ]);

        Assert.Contains("ListArray", message, StringComparison.Ordinal);
        Assert.Contains("ListList", message, StringComparison.Ordinal);
        Assert.Contains("ListReadOnly", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Fine", message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_endpoint_declared_as_a_list_must_return_a_paged_result()
    {
        var message = Violations(
            [new EndpointDescriptor("ListCustomers", "GET", "/customers", typeof(string), IsList: true)]);

        Assert.Contains("ListCustomers", message, StringComparison.Ordinal);
        Assert.Contains("PagedResult", message, StringComparison.Ordinal);
    }

    private static string Violations(IEnumerable<EndpointDescriptor> endpoints) =>
        Fixtures.Violations.Of(() => ApiConventions.ListEndpointsReturnPagedResult(endpoints));
}
