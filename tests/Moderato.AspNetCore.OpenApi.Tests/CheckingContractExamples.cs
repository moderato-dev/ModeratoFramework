using Microsoft.AspNetCore.Builder;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// The input of <c>ApiConventions.EveryContractPropertyHasAnExample</c>: every schema property and whether it has an
/// example.
/// </summary>
public sealed class CheckingContractExamples : IAsyncLifetime
{
    private WebApplication _app = null!;
    private IReadOnlyList<OpenApiSchemaProperty> _properties = [];

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync();
        _properties = OpenApiDocuments.SchemaProperties(await _app.DocumentAsync());
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public void A_documented_property_has_an_example() =>
        Assert.Contains(new OpenApiSchemaProperty("OpenAccountRequest", "name", HasExample: true), _properties);

    [Fact]
    public void A_property_without_an_example_is_reported() =>
        Assert.Equal(
            [new OpenApiSchemaProperty("TicketResponse", "note", HasExample: false)],
            _properties.Where(property => !property.HasExample));

    [Fact]
    public void A_list_or_map_of_a_component_has_the_examples_of_that_component() =>
        Assert.Equal((true, true), (
            _properties.Single(p => p is { Schema: "TicketResponse", Property: "watchers" }).HasExample,
            _properties.Single(p => p is { Schema: "TicketResponse", Property: "watchersByRole" }).HasExample));

    [Fact]
    public void Framework_schemas_pass_too() =>
        Assert.All(
            _properties.Where(
                property => property.Schema.Contains("Problem", StringComparison.Ordinal) || property.Schema.StartsWith(
                    "PagedResult",
                    StringComparison.Ordinal)),
            property => Assert.True(property.HasExample, $"{property.Schema}.{property.Property}"));
}
