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
        Assert.Equal(
            ["detail", "field", "messageKey", "parameters"],
            problem.Property("fieldErrors").Items!.Properties!.Keys.Order(StringComparer.Ordinal));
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

    [Theory]
    [InlineData("ProblemDetails")]
    [InlineData("HttpValidationProblemDetails")]
    public void The_code_and_message_key_examples_show_the_shape_of_a_code(string schema)
    {
        var problem = _document.Component(schema);

        Assert.Equal("<area>.<kebab-code>", problem.Property("code").FirstExample()?.GetValue<string>());
        Assert.Equal("<area>.<kebab-code>", problem.Property("messageKey").FirstExample()?.GetValue<string>());
    }

    [Theory]
    [InlineData("ProblemDetails")]
    [InlineData("HttpValidationProblemDetails")]
    public void The_instance_example_shows_the_shape_of_a_path_under_the_api(string schema) =>
        Assert.Equal(
            "/api/<module>/<resource>",
            _document.Component(schema).Property("instance").FirstExample()?.GetValue<string>());

    [Theory]
    [InlineData("ProblemDetails")]
    [InlineData("HttpValidationProblemDetails")]
    public void No_example_names_something_of_the_banking_sample(string schema) =>
        Assert.All(
            _document.Component(schema).Properties!,
            property => Assert.DoesNotMatch(
                "(?i)banking|account|customer",
                Assert.IsType<OpenApiSchema>(property.Value).FirstExample()!.ToJsonString()));
}
