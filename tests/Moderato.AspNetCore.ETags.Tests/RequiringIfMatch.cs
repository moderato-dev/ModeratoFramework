using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Moderato.Results;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ETags.Tests;

/// <summary>Writes: <c>PUT</c> + <c>If-Match</c>. Missing 428, not a version 400, stale 412 (mapped by the endpoint).</summary>
public sealed class RequiringIfMatch : IAsyncLifetime
{
    private const string Uri = "/accounts/1";
    private readonly Accounts _accounts = new();
    private TestApp _app = null!;

    public async ValueTask InitializeAsync() => _app = await TestApp.StartAsync(app =>
    {
        app.MapPut("/accounts/{accountId:long}", RenameAccountEndpoint).RequireIfMatch();
        app.MapPut("/forgotten/{accountId:long}", RenameAccountEndpoint);
    });

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Passes_the_expected_version_to_the_endpoint()
    {
        using var response = await RenameAsync(Uri, request => request.WithIfMatch(new EntityTagHeaderValue("\"3\"")));

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(new EntityTagHeaderValue("\"4\""), response.AssertETag());
        Assert.Equal("Savings", _accounts.Name);
    }

    [Fact]
    public async Task Answers_412_when_the_endpoint_finds_another_version()
    {
        using var response = await RenameAsync(Uri, request => request.WithIfMatch(new EntityTagHeaderValue("\"2\"")));

        await response.AssertProblemAsync(HttpStatusCode.PreconditionFailed, "concurrency.stale-version");
        Assert.Equal("Checking", _accounts.Name);
    }

    [Fact]
    public async Task Answers_428_when_If_Match_is_missing()
    {
        using var response = await RenameAsync(Uri);

        await response.AssertProblemAsync(HttpStatusCode.PreconditionRequired, "precondition.if-match-required");
        Assert.Equal("Checking", _accounts.Name);
    }

    [Theory]
    [InlineData("W/\"3\"")]
    [InlineData("*")]
    [InlineData("\"abc\"")]
    [InlineData("\"3\", \"4\"")]
    public async Task Answers_400_when_If_Match_is_not_one_version_ETag(string ifMatch)
    {
        using var response = await RenameAsync(Uri, request => request.Headers.TryAddWithoutValidation("If-Match", ifMatch));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "precondition.if-match-invalid");
        Assert.Equal("Checking", _accounts.Name);
    }

    [Fact]
    public async Task Refuses_an_IfMatchVersion_parameter_on_an_endpoint_without_RequireIfMatch()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => RenameAsync("/forgotten/1"));

        Assert.Contains(".RequireIfMatch()", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Documents_the_If_Match_header_and_its_problems_in_the_endpoint_metadata()
    {
        var endpoint = Assert.Single(_app.Endpoints.OfType<RouteEndpoint>(), e => e.RoutePattern.RawText == "/accounts/{accountId:long}");

        var header = endpoint.Metadata.GetRequiredMetadata<IfMatchMetadata>();
        Assert.Equal("If-Match", header.HeaderName);
        Assert.True(header.IsRequired);
        var statuses = endpoint.Metadata.OfType<IProducesResponseTypeMetadata>().Select(m => m.StatusCode).ToList();
        Assert.Contains(StatusCodes.Status412PreconditionFailed, statuses);
        Assert.Contains(StatusCodes.Status428PreconditionRequired, statuses);
    }

    // The idiom: the expected version is a typed parameter; the handler compares it with the loaded aggregate.
    private IResult RenameAccountEndpoint(long accountId, RenameAccountRequest request, IfMatchVersion expected, HttpContext context) =>
        _accounts.Rename(request.Name, expected.Version).Match(
            version => Microsoft.AspNetCore.Http.Results.Ok().WithETag(version, context),
            error => TypedResults.Problem(statusCode: StatusCodes.Status412PreconditionFailed,
                extensions: new Dictionary<string, object?> { ["code"] = error.Code }));

    private Task<HttpResponseMessage> RenameAsync(string uri, Action<HttpRequestMessage>? configure = null) =>
        _app.SendAsync(HttpMethod.Put, uri, request =>
        {
            request.Content = JsonContent.Create(new RenameAccountRequest("Savings"));
            configure?.Invoke(request);
        });

    private sealed record RenameAccountRequest(string Name);

    /// <summary>The application layer: compares the expected version with the stored one (412 at the edge).</summary>
    private sealed class Accounts
    {
        private long _version = 3;

        public string Name { get; private set; } = "Checking";

        public Result<long, StaleVersionError> Rename(string name, long expectedVersion)
        {
            if (expectedVersion != _version) return new StaleVersionError(expectedVersion, _version);
            Name = name;
            return ++_version;
        }
    }
}

/// <summary>Stand-in for the error the handler returns when <c>If-Match</c> names another version (412).</summary>
/// <param name="Expected">The version of <c>If-Match</c>.</param>
/// <param name="Actual">The stored version.</param>
internal sealed record StaleVersionError(long Expected, long Actual) : DomainError("concurrency.stale-version");
