using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;
using Moderato.Contracts;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary>
/// Data annotations and binding failures: 400 in the same Problem Details shape, without a source generator.
/// </summary>
public sealed class ValidatingRequests : IAsyncLifetime
{
    private const string SecretInput = "secret-input-xyz";

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync(app =>
        {
            app.MapMethods(
                "/banking/customers/eligible",
                [HttpMethods.Query],
                (PageRequest query) => TypedResults.Ok(query));
            app.MapPost("/banking/samples", (SampleRequest request) => TypedResults.Ok(request));
            app.MapGet("/banking/accounts/{accountId}", (Guid accountId) => TypedResults.Ok(accountId));
        });
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Every_failing_attribute_of_a_field_is_listed()
    {
        using var response = await OpenAccountAsync(new { name = "Far too long for an account 123" });

        var problem = await response.AssertValidationProblemAsync("Name");
        Assert.Equal(2, problem.Errors["Name"].Length);
        Assert.False(string.IsNullOrEmpty(problem.GetTraceId()));
    }

    [Fact]
    public async Task Required_field_left_empty_is_400()
    {
        using var response = await OpenAccountAsync(new { name = "" });

        var problem = await response.AssertValidationProblemAsync("Name");
        Assert.Equal(["The Name field is required."], problem.Errors["Name"]);
    }

    [Fact]
    public async Task Nested_objects_and_list_items_are_named_by_their_path()
    {
        using var response = await OpenAccountAsync(
            new
            {
                name = "Holiday",
                holders = new[] {
                new { email = "jan@example.com" },
                new { email = "not a mail" }
            }
            });

        var problem = await response.AssertValidationProblemAsync("Holders[1].Email");
        Assert.Single(problem.Errors);
    }

    [Fact]
    public async Task Each_failing_attribute_has_a_message_key_with_parameters_and_a_translated_text()
    {
        _client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl");
        using var response = await OpenAccountAsync(
            new { name = "Far too long for an account 123", holders = new[] { new { email = "not a mail" } } });

        var problem = await response.AssertValidationProblemAsync("Name");
        Assert.Equal(
            """
            [{"field":"Name","messageKey":"validation.too-long","parameters":{"maximum":20},"detail":"Gebruik hoogstens 20 tekens."},{"field":"Name","messageKey":"validation.invalid","parameters":{},"detail":"Deze waarde is niet geldig."},{"field":"Holders[0].Email","messageKey":"validation.email","parameters":{},"detail":"Vul een e-mailadres in, zoals naam@example.com."}]
            """,
            problem.Extensions["fieldErrors"]?.ToString());
    }

    [Theory]
    [InlineData("""{"text":"abc","count":5}""", """[{"field":"Text","detail":"Own text."}]""")]
    [InlineData(
        """{"text":"a","count":11}""",
        """[{"field":"Count","messageKey":"validation.out-of-range","parameters":"""
        + """{"minimum":1,"maximum":10},"detail":"Enter a number from 1 to 10."}]""")]
    [InlineData(
        """{"text":"a","count":5,"items":[]}""",
        """[{"field":"Items","messageKey":"validation.too-few","parameters":"""
        + """{"minimum":1},"detail":"Choose at least 1."}]""")]
    [InlineData(
        """{"text":"a","count":"x"}""",
        """[{"field":"$.count","messageKey":"validation.invalid","parameters":"""
        + """{},"detail":"This value is not valid."}]""")]
    [InlineData("[1]", "[]")]
    public async Task The_message_key_follows_the_check_and_an_own_text_has_none(string body, string fieldErrors)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await _client.PostAsync(
            new Uri("/banking/samples", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

        var problem = await response.AssertValidationProblemAsync();
        Assert.Equal(fieldErrors, problem.Extensions["fieldErrors"]?.ToString());
    }

    [Fact]
    public async Task Contracts_of_other_assemblies_are_validated()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Query,
            new Uri("/banking/customers/eligible", UriKind.Relative))
        {
            Content = JsonContent.Create(new { page = 1, pageSize = 500 }),
        };

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        await response.AssertValidationProblemAsync(nameof(PageRequest.PageSize));
    }

    [Fact]
    public async Task Valid_request_reaches_the_handler()
    {
        using var response = await OpenAccountAsync(
            new { name = "Holiday", holders = new[] { new { email = "jan@example.com" } } });

        await response.AssertCreatedAsync();
    }

    [Fact]
    public async Task Malformed_json_is_400_without_echoing_the_input()
    {
        using var content = new StringContent($$"""{"name":"{{SecretInput}}""", Encoding.UTF8, "application/json");

        using var response = await OpenAccountAsync(content);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest);
        Assert.DoesNotContain(SecretInput, await ReadAsync(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wrong_json_type_is_400_without_internal_type_names()
    {
        using var content = new StringContent("""{"name":5}""", Encoding.UTF8, "application/json");

        using var response = await OpenAccountAsync(content);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest);
        var body = await ReadAsync(response);
        Assert.DoesNotContain("System.", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Fixtures", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unparsable_route_value_is_a_400_problem()
    {
        using var response = await _client.GetAsync(
            new Uri($"/banking/accounts/{SecretInput}", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest);
        Assert.DoesNotContain(SecretInput, await ReadAsync(response), StringComparison.Ordinal);
    }

    private async Task<HttpResponseMessage> OpenAccountAsync(object body)
    {
        using var content = JsonContent.Create(body);
        return await OpenAccountAsync(content);
    }

    private Task<HttpResponseMessage> OpenAccountAsync(HttpContent content) =>
        _client.PostAsync(
            new Uri("/banking/customers/1/accounts", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

    private static Task<string> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    private sealed record SampleRequest
    {
        [MaxLength(2, ErrorMessage = "Own text.")]
        public required string Text { get; init; }

        [Range(1, 10)]
        public required int Count { get; init; }

        [MinLength(1)]
        public IReadOnlyList<string> Items { get; init; } = ["one"];
    }
}
