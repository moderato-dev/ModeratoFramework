using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.OpenApi;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// Contracts carry their XML docs and data annotations into the schemas the frontend client is generated from.
/// </summary>
public sealed class DocumentingContracts : IAsyncLifetime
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
    public void An_xml_example_becomes_the_schema_example() =>
        Assert.Equal(
            "Holiday savings",
            _document.Component("OpenAccountRequest").Property("name").FirstExample()?.GetValue<string>());

    [Fact]
    public void An_example_is_typed_like_its_schema()
    {
        var response = _document.Component("OpenAccountResponse");

        Assert.Equal(42, response.Property("customerId").FirstExample()?.GetValue<long>());
        Assert.Equal(
            "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47",
            response.Property("accountId").FirstExample()?.GetValue<string>());
    }

    [Fact]
    public void A_string_property_gets_a_string_example() =>
        Assert.Equal(
            JsonValueKind.String,
            _document.Component("OpenAccountResponse").Property("receiptNumber").FirstExample()?.GetValueKind());

    [Fact]
    public void Inherited_properties_get_the_examples_of_their_declaring_assembly()
    {
        var query = _document.Component("EligibleCustomersQuery");

        Assert.Equal(1, query.Property("page").FirstExample()?.GetValue<int>());
        Assert.Equal(25, query.Property("pageSize").FirstExample()?.GetValue<int>());
    }

    [Fact]
    public async Task A_null_example_is_JSON_null_not_the_text_null()
    {
        using var json = System.Text.Json.JsonDocument.Parse(
            await OpenApiDocuments.GetJsonAsync(
                _app.Services,
                cancellationToken: TestContext.Current.CancellationToken));

        var examples = json.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(
            "OpenAccountRequest")
            .GetProperty("properties").GetProperty("reference").GetProperty("examples");

        Assert.Equal(System.Text.Json.JsonValueKind.Null, Assert.Single(examples.EnumerateArray()).ValueKind);
    }

    [Fact]
    public void A_list_example_is_json()
    {
        var page = _document.Component("PagedResultOfCustomerLookupItem");

        Assert.IsType<JsonArray>(page.Property("items").FirstExample());
    }

    [Fact]
    public void A_summary_becomes_the_description()
    {
        Assert.Equal(
            "The name the customer gives the account.",
            _document.Component("OpenAccountRequest").Property("name").Description);
        Assert.Equal("Opens an account for a customer.", _document.Component("OpenAccountRequest").Description);
    }

    [Fact]
    public void A_description_does_not_depend_on_how_the_source_wraps_its_lines() =>
        Assert.Equal(
            "The name the customer gives the account.",
            _document.Component("OpenAccountRequest").Property("name").Description);

    [Fact]
    public void A_paragraph_continues_the_text_as_markdown_renders_a_single_line_break() =>
        Assert.Equal(
            "A customer who can open an account. Paged by the query.",
            _document.Component("CustomerLookupItem").Description);

    [Fact]
    public void Data_annotations_become_constraints()
    {
        var name = _document.Component("OpenAccountRequest").Property("name");

        Assert.Equal(50, name.MaxLength);
        Assert.Equal("^[A-Za-z ]+$", name.Pattern);
        Assert.Contains("name", _document.Component("OpenAccountRequest").Required!);
    }

    [Fact]
    public void Numbers_are_numbers_not_strings()
    {
        var page = _document.Component("EligibleCustomersQuery").Property("page");

        Assert.Equal(JsonSchemaType.Integer, page.Type);
        Assert.Null(page.Pattern);
        Assert.Equal("1", page.Minimum);
    }
}
