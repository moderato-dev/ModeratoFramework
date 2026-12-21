using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.OpenApi;
using Moderato.Testing.Architecture;

namespace Banking.ConventionTests;

// <snippet:api-conventions>
// endpoints from Moderato.AspNetCore.Endpoints, the document from Moderato.AspNetCore.OpenApi.
/// <summary>
/// The HTTP API's rules, checked on the mapped endpoints and the OpenAPI document of the running host.
/// </summary>
public sealed class FollowingTheApiConventions(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public void Every_list_endpoint_answers_a_page() =>
        ApiConventions.ListEndpointsReturnPagedResult(EndpointCatalog.Describe(host.Services)
            .Select(endpoint => new EndpointDescriptor(
                endpoint.Name, endpoint.HttpMethod, endpoint.Route, endpoint.ResponseType, endpoint.IsList)));

    [Fact]
    public async Task Every_contract_property_has_an_example()
    {
        var document =
            await OpenApiDocuments.GetAsync(host.Services, cancellationToken: TestContext.Current.CancellationToken);

        ApiConventions.EveryContractPropertyHasAnExample(OpenApiDocuments.SchemaProperties(document)
            .Select(property => new SchemaProperty(property.Schema, property.Property, property.HasExample)));
    }

    [Fact]
    public async Task Every_response_with_an_ETag_has_a_version()
    {
        var document =
            await OpenApiDocuments.GetAsync(host.Services, cancellationToken: TestContext.Current.CancellationToken);

        ApiConventions.ETagResponsesCarryAVersion(OpenApiDocuments.ETagResponses(document)
            .Select(response => new ETagResponse(response.Operation, response.HasVersion)));
    }
}
// </snippet:api-conventions>
