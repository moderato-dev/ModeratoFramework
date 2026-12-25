using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Moderato.Testing.Integration.TestApp;
using Xunit.Sdk;

namespace Moderato.Testing.Integration.Tests;

/// <summary>The helpers for the scenario table of integration tests (dotnet-testing: integration-tests.md).</summary>
public sealed class CheckingHttpConventions(
    ModeratoWebApplicationFactory<Program> app
) : IClassFixture<ModeratoWebApplicationFactory<Program>>,
    IDisposable
{
    private readonly HttpClient _client = app.CreateClientAs(TestUser.Default);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _client.Dispose();

    [Fact]
    public async Task Created_returns_the_Location()
    {
        using var response = await _client.SendAsync(HttpMethod.Post, "/items");

        Assert.Equal("/items/42", (await response.AssertCreatedAsync()).OriginalString);
    }

    [Fact]
    public async Task A_status_mismatch_fails_showing_the_response_body()
    {
        using var response = await _client.SendAsync(HttpMethod.Get, "/problems/rule");

        var failure = await Assert.ThrowsAnyAsync<XunitException>(() => response.AssertStatusAsync(HttpStatusCode.OK));

        Assert.Contains("accounts.max-reached", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_business_rule_problem_is_matched_by_status_and_code()
    {
        using var response = await _client.SendAsync(HttpMethod.Get, "/problems/rule");

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "accounts.max-reached");

        Assert.Equal("accounts.max-reached", problem.GetCode());
        Assert.Equal(5, problem.GetParameter<int>("maximum"));
        Assert.Equal("A customer can have at most 5 accounts.", problem.Detail);
    }

    [Fact]
    public async Task A_problem_with_another_code_fails_the_assertion()
    {
        using var response = await _client.SendAsync(HttpMethod.Get, "/problems/rule");

        await Assert.ThrowsAnyAsync<XunitException>(
            () => response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "accounts.blocked"));
    }

    [Fact]
    public async Task A_validation_problem_is_matched_by_its_invalid_fields()
    {
        using var response = await _client.SendAsync(HttpMethod.Post, "/problems/validation");

        var problem = await response.AssertValidationProblemAsync("Name");

        Assert.Equal(["The Name field is required."], problem.Errors["Name"]);
    }

    [Fact]
    public async Task A_validation_problem_without_the_expected_field_fails_the_assertion()
    {
        using var response = await _client.SendAsync(HttpMethod.Post, "/problems/validation");

        await Assert.ThrowsAnyAsync<XunitException>(() => response.AssertValidationProblemAsync("Email"));
    }

    [Fact]
    public async Task An_unexpected_error_is_a_generic_problem_with_a_trace_id()
    {
        using var response = await _client.SendAsync(HttpMethod.Get, "/problems/unexpected");

        var problem = await response.AssertProblemAsync(HttpStatusCode.InternalServerError);

        Assert.NotNull(problem.GetTraceId());
        Assert.DoesNotContain("Sensitive internals", problem.Detail ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_ETag_sent_back_as_If_None_Match_gives_304()
    {
        using var first = await _client.SendAsync(HttpMethod.Get, "/items/1");
        var etag = first.AssertETag();

        using var second = await _client.SendAsync(
            HttpMethod.Get,
            "/items/1",
            configure: request => request.WithIfNoneMatch(etag));

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task A_response_without_an_ETag_fails_the_assertion()
    {
        using var response = await _client.SendAsync(HttpMethod.Post, "/items");

        Assert.ThrowsAny<XunitException>(() => response.AssertETag());
    }

    [Fact]
    public async Task The_current_ETag_as_If_Match_is_accepted()
    {
        using var response = await _client.SendAsync(HttpMethod.Put, "/items/1",
            configure: request => request.WithIfMatch(new EntityTagHeaderValue(TestAppSettings.CurrentETag)));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task A_stale_ETag_as_If_Match_gives_412()
    {
        using var response = await _client.SendAsync(
            HttpMethod.Put,
            "/items/1",
            configure: request => request.WithIfMatch(new EntityTagHeaderValue("\"0\"")));

        await response.AssertProblemAsync(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task The_Idempotency_Key_header_is_sent()
    {
        using var response = await _client.SendAsync(
            HttpMethod.Post,
            "/orders",
            configure: request => request.WithIdempotencyKey("order-1"));

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal("\"order-1\"", await response.Content.ReadFromJsonAsync<string>(Cancellation));
    }

    [Fact]
    public async Task A_body_is_sent_as_JSON_in_the_convention_of_the_API()
    {
        using var response = await _client.SendAsync(
            HttpMethod.Post,
            "/echo",
            new { Page = 2, PageSize = 3 });

        Assert.Equal(
            ("application/json", """{"page":2,"pageSize":3}"""),
            (response.Content.Headers.ContentType?.MediaType, await response.Content.ReadAsStringAsync(Cancellation)));
    }

    [Fact]
    public async Task Ready_made_content_is_sent_as_it_is()
    {
        using var patch = new StringContent("[]", Encoding.UTF8, "application/json-patch+json");
        using var response = await _client.SendAsync(HttpMethod.Post, "/echo", patch);

        Assert.Equal(
            ("application/json-patch+json", "[]"),
            (response.Content.Headers.ContentType?.MediaType, await response.Content.ReadAsStringAsync(Cancellation)));
    }

    [Fact]
    public async Task An_absolute_Location_can_be_followed()
    {
        using var response = await _client.SendAsync(
            HttpMethod.Get,
            new Uri(_client.BaseAddress!,
            "/time").AbsoluteUri);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task QUERY_sends_the_search_as_the_body_and_the_page_carries_its_metadata()
    {
        using var response = await _client.QueryAsJsonAsync(
            new Uri("/customers", UriKind.Relative),
            new CustomerQuery { Page = 2, PageSize = 2 },
            Cancellation);

        var page = await response.ReadPageAsync<string>(Cancellation);

        Assert.Equal(["Cid", "Dee"], page.Items);
        Assert.Equal((2, 2, 5L, 3), (page.Page, page.PageSize, page.TotalItems, page.TotalPages));
    }

    [Fact]
    public async Task A_page_of_items_that_need_converters_is_read_with_the_apps_JSON_options()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"items":["Monday"],"page":1,"pageSize":25,"totalItems":1,"totalPages":1}""",
                Encoding.UTF8,
                "application/json"),
        };
        var options = new JsonSerializerOptions(JsonSerializerOptions.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        var page = await response.ReadPageAsync<DayOfWeek>(options, Cancellation);

        Assert.Equal([DayOfWeek.Monday], page.Items);
    }
}
