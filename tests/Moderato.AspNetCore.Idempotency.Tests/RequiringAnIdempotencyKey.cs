using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Idempotency.Tests;

/// <summary>
/// Create endpoints with <c>.RequireIdempotencyKey()</c> (ADR-0021): same key and request ⇒ the stored response, the
/// handler runs once; same key, other request ⇒ 422; still in flight ⇒ 409; scoped per tenant, user and endpoint; kept
/// 24 h.
/// </summary>
public sealed class RequiringAnIdempotencyKey : IAsyncLifetime
{
    private const string Uri = "/customers/42/accounts";
    private readonly Accounts _accounts = new();
    private TestApp _app = null!;

    public async ValueTask InitializeAsync() => _app = await TestApp.StartAsync(app =>
    {
        app.MapPost(
            "/customers/{customerId:long}/accounts",
            (long customerId, OpenAccountRequest request) => _accounts.OpenAsync(customerId, request))
            .RequireIdempotencyKey();
        app.MapPost(
            "/customers/{customerId:long}/cards",
            (long customerId, OpenAccountRequest request) => _accounts.OpenAsync(customerId, request))
            .RequireIdempotencyKey();
        app.MapPost("/notes", (OpenAccountRequest request) => _accounts.OpenAsync(0, request));
    });

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Runs_the_handler_once_and_replays_the_stored_response()
    {
        using var client = _app.CreateClient();
        using var first = await PostAsync(client, Uri, "key-1");
        var location = await first.AssertCreatedAsync();

        using var second = await PostAsync(client, Uri, "key-1");

        Assert.Equal(1, _accounts.Runs);
        Assert.Equal(location, await second.AssertCreatedAsync());
        Assert.Equal(first.AssertETag(), second.AssertETag());
        Assert.Equal(await BodyAsync(first), await BodyAsync(second));
        Assert.Equal("application/json", second.Content.Headers.ContentType?.MediaType);
        Assert.Equal(["true"], second.Headers.GetValues(IdempotencyHeaders.Replayed));
        Assert.False(first.Headers.Contains(IdempotencyHeaders.Replayed));
    }

    [Fact]
    public async Task Replays_only_the_selected_headers()
    {
        using var client = _app.CreateClient();
        using var first = await PostAsync(client, Uri, "key-1");

        using var second = await PostAsync(client, Uri, "key-1");

        Assert.True(first.Headers.Contains("X-Not-Replayed"));
        Assert.False(second.Headers.Contains("X-Not-Replayed"));
    }

    [Fact]
    public async Task Answers_400_when_the_key_is_missing()
    {
        using var client = _app.CreateClient();

        using var response = await PostAsync(client, Uri, key: null);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, IdempotencyProblemCodes.KeyMissing);
        Assert.Equal(0, _accounts.Runs);
    }

    [Theory]
    [InlineData("with space")]
    [InlineData("café")]
    public async Task Answers_400_for_a_key_that_is_not_1_to_255_visible_ASCII_characters(string key)
    {
        using var client = _app.CreateClient();

        using var response = await PostAsync(client, Uri, key);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, IdempotencyProblemCodes.KeyInvalid);
        Assert.Equal(0, _accounts.Runs);
    }

    [Fact]
    public async Task Answers_400_for_a_key_longer_than_255_characters()
    {
        using var client = _app.CreateClient();

        using var response = await PostAsync(client, Uri, new string('k', 256));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, IdempotencyProblemCodes.KeyInvalid);
    }

    [Fact]
    public async Task Sends_the_key_twice_with_the_testing_helper()
    {
        using var client = _app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Uri, UriKind.Relative))
        {
            Content = JsonContent.Create(new OpenAccountRequest("Savings"))
        };

        using var first = await client.SendAsync(
            request.WithIdempotencyKey(new string('k', 255)),
            TestContext.Current.CancellationToken);

        await first.AssertCreatedAsync();
    }

    [Fact]
    public async Task Answers_422_when_the_key_is_reused_with_another_body()
    {
        using var client = _app.CreateClient();
        using var first = await PostAsync(client, Uri, "key-1", "Savings");

        using var second = await PostAsync(client, Uri, "key-1", "Holiday");

        await second.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, IdempotencyProblemCodes.KeyReused);
        Assert.Equal(1, _accounts.Runs);
    }

    [Fact]
    public async Task Answers_422_when_the_key_is_reused_for_another_resource_of_the_endpoint()
    {
        using var client = _app.CreateClient();
        using var first = await PostAsync(client, Uri, "key-1");

        using var second = await PostAsync(client, "/customers/43/accounts", "key-1");

        await second.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, IdempotencyProblemCodes.KeyReused);
    }

    [Fact]
    public async Task Answers_409_with_Retry_After_while_the_first_request_is_in_flight()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _accounts.Next = async (customerId, request) =>
        {
            started.SetResult();
            await release.Task;
            return await Accounts.Created(customerId, request);
        };
        var first = PostWithOwnClientAsync();
        await started.Task;
        using var client = _app.CreateClient();

        using var second = await PostAsync(client, Uri, "key-1");
        release.SetResult();
        using var firstResponse = await first;

        await second.AssertProblemAsync(HttpStatusCode.Conflict, IdempotencyProblemCodes.InFlight);
        Assert.Equal(TimeSpan.FromSeconds(1), second.Headers.RetryAfter?.Delta);
        await firstResponse.AssertCreatedAsync();
    }

    [Fact]
    public async Task Lets_the_client_retry_after_the_handler_threw()
    {
        _accounts.Next = (_, _) => throw new InvalidOperationException("Database unreachable.");
        using var client = _app.CreateClient();
        await Assert.ThrowsAsync<InvalidOperationException>(() => PostAsync(client, Uri, "key-1"));
        _accounts.Next = Accounts.Created;

        using var retry = await PostAsync(client, Uri, "key-1");

        await retry.AssertCreatedAsync();
        Assert.Equal(2, _accounts.Runs);
    }

    [Theory]
    [InlineData(StatusCodes.Status400BadRequest)]
    [InlineData(StatusCodes.Status409Conflict)]
    [InlineData(StatusCodes.Status412PreconditionFailed)]
    [InlineData(StatusCodes.Status429TooManyRequests)]
    [InlineData(StatusCodes.Status500InternalServerError)]
    [InlineData(StatusCodes.Status503ServiceUnavailable)]
    public async Task Does_not_store_an_answer_a_retry_may_change(int status)
    {
        _accounts.Next = (_, _) => Accounts.Status(status);
        using var client = _app.CreateClient();
        using var first = await PostAsync(client, Uri, "key-1");
        Assert.Equal(status, (int)first.StatusCode);
        _accounts.Next = Accounts.Created;

        using var retry = await PostAsync(client, Uri, "key-1");

        await retry.AssertCreatedAsync();
    }

    [Theory]
    [InlineData(StatusCodes.Status404NotFound)]
    [InlineData(StatusCodes.Status410Gone)]
    [InlineData(StatusCodes.Status422UnprocessableEntity)]
    public async Task Replays_a_business_outcome_of_the_handler(int status)
    {
        _accounts.Next = (_, _) => Accounts.Status(status);
        using var client = _app.CreateClient();
        using var first = await PostAsync(client, Uri, "key-1");
        _accounts.Next = Accounts.Created;

        using var retry = await PostAsync(client, Uri, "key-1");

        await retry.AssertProblemAsync((HttpStatusCode)status, $"test.{status}");
        Assert.Equal(1, _accounts.Runs);
    }

    [Fact]
    public async Task Keeps_the_keys_of_users_apart()
    {
        using var alice = _app.CreateClient(userId: "alice");
        using var bob = _app.CreateClient(userId: "bob");
        using var first = await PostAsync(alice, Uri, "key-1");

        using var second = await PostAsync(bob, Uri, "key-1");

        Assert.NotEqual(await first.AssertCreatedAsync(), await second.AssertCreatedAsync());
        Assert.Equal(2, _accounts.Runs);
    }

    [Fact]
    public async Task Keeps_the_keys_of_tenants_apart()
    {
        using var acme = _app.CreateClient(tenantId: TestTenants.Acme);
        using var globex = _app.CreateClient(tenantId: TestTenants.Globex);
        using var first = await PostAsync(acme, Uri, "key-1");

        using var second = await PostAsync(globex, Uri, "key-1");

        await second.AssertCreatedAsync();
        Assert.Equal(2, _accounts.Runs);
    }

    [Fact]
    public async Task Keeps_the_keys_of_endpoints_apart()
    {
        using var client = _app.CreateClient();
        using var first = await PostAsync(client, Uri, "key-1");

        using var second = await PostAsync(client, "/customers/42/cards", "key-1");

        await second.AssertCreatedAsync();
        Assert.Equal(2, _accounts.Runs);
    }

    [Fact]
    public async Task Forgets_a_key_after_24_hours()
    {
        using var client = _app.CreateClient();
        using var first = await PostAsync(client, Uri, "key-1");
        _app.Time.Advance(TimeSpan.FromHours(24));

        using var second = await PostAsync(client, Uri, "key-1", "Holiday");

        await second.AssertCreatedAsync();
        Assert.Equal(2, _accounts.Runs);
    }

    [Fact]
    public async Task Leaves_endpoints_without_RequireIdempotencyKey_alone()
    {
        using var client = _app.CreateClient();

        using var response = await PostAsync(client, "/notes", key: null);

        await response.AssertCreatedAsync();
    }

    [Fact]
    public async Task Documents_the_header_and_its_problems_in_the_endpoint_metadata()
    {
        var endpoint = Assert.Single(
            _app.Endpoints.OfType<RouteEndpoint>(),
            e => e.RoutePattern.RawText == "/customers/{customerId:long}/accounts");

        var header = endpoint.Metadata.GetRequiredMetadata<IdempotencyKeyMetadata>();
        Assert.Equal("Idempotency-Key", header.HeaderName);
        Assert.True(header.IsRequired);
        var statuses = endpoint.Metadata.OfType<IProducesResponseTypeMetadata>().Select(m => m.StatusCode).ToList();
        Assert.Contains(StatusCodes.Status409Conflict, statuses);
        Assert.Contains(StatusCodes.Status422UnprocessableEntity, statuses);
    }

    private async Task<HttpResponseMessage> PostWithOwnClientAsync()
    {
        using var client = _app.CreateClient();
        return await PostAsync(client, Uri, "key-1");
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string uri,
        string? key,
        string name = "Savings")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, UriKind.Relative))
        {
            Content = JsonContent.Create(new OpenAccountRequest(name))
        };
        if (key is not null)
            request.Headers.TryAddWithoutValidation(IdempotencyHeaders.Key, key);
        return SendAsync(client, request);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpRequestMessage request)
    {
        using (request)
        {
            return await client.SendAsync(request, TestContext.Current.CancellationToken);
        }
    }

    private static Task<string> BodyAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
