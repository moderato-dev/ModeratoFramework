using Microsoft.AspNetCore.Builder;
using Microsoft.OpenApi;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>Every declared problem is documented as Problem Details with the Moderato members.</summary>
public sealed class DocumentingProblems : IAsyncLifetime
{
    private const string ProblemJson = "application/problem+json";

    private WebApplication _app = null!;
    private OpenApiDocument _document = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync();
        _document = await _app.DocumentAsync();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Theory]
    [InlineData("400")]
    [InlineData("404")]
    [InlineData("409")]
    [InlineData("422")]
    public void Each_declared_problem_is_a_problem_json_response(string status)
    {
        var responses = _document.Operation("/api/banking/customers/{customerId}/accounts", "POST").Responses!;

        Assert.Contains(ProblemJson, responses[status].Content!.Keys);
    }

    [Theory]
    [InlineData("ProblemDetails")]
    [InlineData("HttpValidationProblemDetails")]
    public void A_problem_has_code_message_key_parameters_and_trace_id(string schema)
    {
        var problem = _document.Component(schema);

        Assert.Equal(JsonSchemaType.String, problem.Property("code").Type);
        Assert.Equal(JsonSchemaType.String, problem.Property("messageKey").Type);
        Assert.Equal(JsonSchemaType.Object, problem.Property("parameters").Type);
        Assert.Equal(JsonSchemaType.String, problem.Property("traceId").Type);
    }

    [Fact]
    public void Every_problem_member_has_an_example() =>
        Assert.All(
            _document.Component("HttpValidationProblemDetails").Properties!,
            property => Assert.NotNull(Assert.IsType<OpenApiSchema>(property.Value).FirstExample()));

    [Theory]
    [InlineData("ProblemDetails")]
    [InlineData("HttpValidationProblemDetails")]
    public void The_type_example_shows_the_shape_of_the_link_not_an_error_of_some_app(string schema) =>
        Assert.Equal(
            "https://docs.example.com/errors/<code>",
            _document.Component(schema).Property("type").FirstExample()?.GetValue<string>());

    [Fact]
    public void The_instance_example_is_a_path_under_the_api() =>
        Assert.Equal(
            "/api/banking/customers/42/accounts",
            _document.Component("ProblemDetails").Property("instance").FirstExample()?.GetValue<string>());
}
