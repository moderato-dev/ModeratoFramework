using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ETags.Tests;

/// <summary>
/// Reads: <c>ETag</c> from the aggregate version, <c>HEAD</c> = headers only, <c>If-None-Match</c> → 304.
/// </summary>
public sealed class ReturningAnETag : IAsyncLifetime
{
    private const string Uri = "/accounts/1";
    private static readonly EntityTagHeaderValue Current = new("\"7\"");

    private TestApp _app = null!;

    public async ValueTask InitializeAsync() => _app = await TestApp.StartAsync(app =>
    {
        // GET and HEAD in one mapping; the handler is the same.
        app.MapGetAndHead("/accounts/{accountId:long}", HandleAsync).ProducesETag();
        app.MapPut("/accounts/{accountId:long}", HandleAsync);
        app.MapGet("/plain/{accountId:long}", HandleAsync);
    });

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Sets_the_ETag_of_the_version_on_a_GET()
    {
        using var response = await _app.SendAsync(HttpMethod.Get, Uri);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(Current, response.AssertETag());
        Assert.Equal(
            "{\"id\":1,\"version\":7}",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Answers_304_without_a_body_when_If_None_Match_is_the_current_ETag()
    {
        using var response = await _app.SendAsync(HttpMethod.Get, Uri, request => request.WithIfNoneMatch(Current));

        await response.AssertStatusAsync(HttpStatusCode.NotModified);
        Assert.Equal(Current, response.AssertETag());
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Answers_304_when_If_None_Match_lists_the_current_ETag_among_others()
    {
        using var response = await _app.SendAsync(HttpMethod.Get, Uri, request => request
            .WithIfNoneMatch(new EntityTagHeaderValue("\"5\""))
            .WithIfNoneMatch(Current));

        await response.AssertStatusAsync(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task Compares_If_None_Match_weakly()
    {
        using var response = await _app.SendAsync(
            HttpMethod.Get,
            Uri,
            request => request.WithIfNoneMatch(new EntityTagHeaderValue("\"7\"", isWeak: true)));

        await response.AssertStatusAsync(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task Answers_304_for_If_None_Match_any()
    {
        using var response = await _app.SendAsync(
            HttpMethod.Get,
            Uri,
            request => request.WithIfNoneMatch(EntityTagHeaderValue.Any));

        await response.AssertStatusAsync(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task Answers_200_with_the_body_when_the_version_changed()
    {
        using var response = await _app.SendAsync(
            HttpMethod.Get,
            Uri,
            request => request.WithIfNoneMatch(new EntityTagHeaderValue("\"6\"")));

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.NotEmpty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Answers_HEAD_with_the_headers_and_no_body()
    {
        using var response = await _app.SendAsync(HttpMethod.Head, Uri);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(Current, response.AssertETag());
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Answers_HEAD_with_304_when_If_None_Match_is_the_current_ETag()
    {
        using var response = await _app.SendAsync(HttpMethod.Head, Uri, request => request.WithIfNoneMatch(Current));

        await response.AssertStatusAsync(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task Sets_the_new_ETag_on_a_write_and_ignores_If_None_Match_there()
    {
        using var response = await _app.SendAsync(HttpMethod.Put, Uri, request => request.WithIfNoneMatch(Current));

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(Current, response.AssertETag());
    }

    [Fact]
    public async Task Is_needed_because_MapGet_alone_does_not_answer_HEAD()
    {
        using var response = await _app.SendAsync(HttpMethod.Head, "/plain/1");

        await response.AssertStatusAsync(HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task Documents_the_304_response_in_the_endpoint_metadata()
    {
        var endpoint = Assert.Single(_app.Endpoints
            .OfType<RouteEndpoint>(), e => e.RoutePattern.RawText == "/accounts/{accountId:long}"
            && e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(HttpMethods.Get) == true);

        Assert.Contains(
            endpoint.Metadata.OfType<IProducesResponseTypeMetadata>(),
            m => m.StatusCode == StatusCodes.Status304NotModified);
        Assert.NotNull(endpoint.Metadata.GetMetadata<ETagMetadata>());
    }

    private static IResult HandleAsync(long accountId, HttpContext context)
    {
        var account = new AccountResponse(accountId, Version: 7);
        return Microsoft.AspNetCore.Http.Results.Ok(account).WithETag(account.Version, context);
    }

    private sealed record AccountResponse(long Id, long Version);
}
