using Microsoft.AspNetCore.Builder;
using Microsoft.OpenApi;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// Typed IDs are their primitive in the document, as on the wire: no <c>{ "value": … }</c> object, no component.
/// </summary>
public sealed class DescribingTypedIds : IAsyncLifetime
{
    private WebApplication _app = null!;
    private OpenApiDocument _document = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync();
        _document = await _app.DocumentAsync();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Theory]
    [InlineData("OpenAccountResponse", "customerId", JsonSchemaType.Integer, "int64")]
    [InlineData("OpenAccountResponse", "accountId", JsonSchemaType.String, "uuid")]
    [InlineData("TicketResponse", "code", JsonSchemaType.String, null)]
    public void An_id_in_a_contract_is_its_primitive(
        string schema,
        string property,
        JsonSchemaType type,
        string? format)
    {
        var id = _document.Component(schema).Property(property);

        Assert.Equal(type, id.Type);
        Assert.Equal(format, id.Format);
        Assert.Null(id.Properties);
    }

    [Fact]
    public void A_value_object_in_a_contract_is_its_primitive()
    {
        var fee = _document.Component("TicketResponse").Property("fee");

        Assert.Equal(JsonSchemaType.Number | JsonSchemaType.Null, fee.Type);
        Assert.Null(fee.Properties);
        Assert.DoesNotContain("TicketFee", _document.Components!.Schemas!.Keys);
    }

    [Fact]
    public void A_nullable_id_is_its_primitive_or_null()
    {
        var branch = _document.Component("OpenAccountRequest").Property("branch");

        Assert.Equal(JsonSchemaType.Integer | JsonSchemaType.Null, branch.Type);
        Assert.Equal("int32", branch.Format);
    }

    [Theory]
    [InlineData("/api/banking/customers/{customerId}/accounts", "POST", "customerId", JsonSchemaType.Integer, "int64")]
    [InlineData("/api/banking/branches/{branch}/tickets/{code}", "GET", "branch", JsonSchemaType.Integer, "int32")]
    [InlineData("/api/banking/branches/{branch}/tickets/{code}", "GET", "code", JsonSchemaType.String, null)]
    [InlineData("/api/banking/branches/{branch}/tickets/{code}", "GET", "account", JsonSchemaType.String, "uuid")]
    public void An_id_in_the_route_or_query_is_its_primitive(
        string path,
        string method,
        string parameter,
        JsonSchemaType type,
        string? format)
    {
        var schema = _document.Operation(path, method).Parameter(parameter).Schema!;

        Assert.Equal(type, schema.Type & ~JsonSchemaType.Null);
        Assert.Equal(format, schema.Format);
    }

    [Fact]
    public void Ids_are_not_components() =>
        Assert.DoesNotContain(
            _document.Components!.Schemas!.Keys,
            name => name.EndsWith("Id", StringComparison.Ordinal) || name is "TicketCode" or "BranchNumber");
}
