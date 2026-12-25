using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures;
using Moderato.AspNetCore.ProblemDetails;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// Headers the other packages attach as endpoint metadata (<see cref="IRequestHeaderMetadata"/>,
/// <see cref="IResponseHeaderMetadata"/>) become header parameters and response headers, next to their
/// 304/409/412/422/428 responses.
/// </summary>
public sealed class DocumentingHeaders : IAsyncLifetime
{
    private WebApplication _app = null!;
    private OpenApiDocument _document = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddOpenApi("v1");
        builder.Services.AddModeratoOpenApi();
        _app = builder.Build();
        _app.MapGetAndHead("/accounts/{accountId:long}", (long accountId) => TypedResults.Ok("Savings"))
            .ProducesETag();
        _app.MapPut("/accounts/{accountId:long}", (long accountId, IfMatchVersion expected) => TypedResults.NoContent())
            .RequireIfMatch();
        _app.MapPost("/accounts", () => TypedResults.Created("/accounts/1", "Savings"))
            .RequireIdempotencyKey();
        _app.MapGroup("/branches/{branch}/logo").MapGet("/{size:int}", (int size) => TypedResults.Ok("Logo"));
        _app.MapPost("/transfers", () => TypedResults.Accepted(new Uri("/transfers/1", UriKind.Relative)))
            .WithMetadata(
                new HeaderOnlyThisTestKnows(),
                new ResponseHeaderMetadata(
                    "X-Rate-Remaining",
                    "Requests left in this minute.",
                    StatusCodes.Status202Accepted));
        await _app.StartAsync(TestContext.Current.CancellationToken);
        _document = await _app.DocumentAsync();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public void A_route_parameter_no_argument_binds_is_documented_too()
    {
        var operation = _document.Operation("/branches/{branch}/logo/{size}", "GET");

        Assert.Equal(["branch", "size"], operation.Parameters!.Select(parameter => parameter.Name).Order());
        Assert.True(operation.Parameter("branch").Required);
    }

    [Fact]
    public void A_required_If_Match_is_a_required_header_parameter()
    {
        var header = _document.Operation("/accounts/{accountId}", "PUT").Parameter("If-Match");

        Assert.Equal(ParameterLocation.Header, header.In);
        Assert.True(header.Required);
        Assert.Contains("412", header.Description, StringComparison.Ordinal);
        Assert.Equal(JsonSchemaType.String, header.Schema!.Type);
    }

    [Fact]
    public void A_required_Idempotency_Key_is_a_required_header_parameter()
    {
        var header = _document.Operation("/accounts", "POST").Parameter("Idempotency-Key");

        Assert.Equal(ParameterLocation.Header, header.In);
        Assert.True(header.Required);
        Assert.Contains("24 hours", header.Description, StringComparison.Ordinal);
        Assert.Contains("fingerprint", header.Description, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("201", "Idempotent-Replayed")]
    [InlineData("422", "Idempotent-Replayed")]
    [InlineData("409", "Link")]
    [InlineData("422", "Link")]
    public void An_idempotent_create_documents_its_response_headers(string status, string header) =>
        Assert.Contains(header, _document.Operation("/accounts", "POST").Responses![status].Headers!.Keys);

    [Fact]
    public void If_None_Match_is_an_optional_header_parameter_of_a_read_with_an_ETag()
    {
        var header = _document.Operation("/accounts/{accountId}", "GET").Parameter("If-None-Match");

        Assert.Equal(ParameterLocation.Header, header.In);
        Assert.False(header.Required);
    }

    [Theory]
    [InlineData("200")]
    [InlineData("304")]
    public void The_ETag_is_a_header_of_the_success_and_not_modified_responses(string status) =>
        Assert.Contains("ETag", _document.Operation("/accounts/{accountId}", "GET").Responses![status].Headers!.Keys);

    [Fact]
    public void A_replay_is_marked_on_the_success_response_and_Retry_After_on_the_409()
    {
        var responses = _document.Operation("/accounts", "POST").Responses!;

        Assert.Contains(IdempotencyHeaders.Replayed, responses["201"].Headers!.Keys);
        Assert.Contains("Retry-After", responses["409"].Headers!.Keys);
        Assert.DoesNotContain("Retry-After", responses["201"].Headers!.Keys);
    }

    [Theory]
    [InlineData("/accounts/{accountId}", "GET", "304")]
    [InlineData("/accounts/{accountId}", "PUT", "412")]
    [InlineData("/accounts/{accountId}", "PUT", "428")]
    [InlineData("/accounts", "POST", "409")]
    [InlineData("/accounts", "POST", "422")]
    public void Each_header_brings_its_responses(string path, string method, string status) =>
        Assert.Contains(status, _document.Operation(path, method).Responses!.Keys);

    [Fact]
    public void Any_package_can_document_its_headers_through_the_two_interfaces()
    {
        var operation = _document.Operation("/transfers", "POST");

        Assert.False(operation.Parameter("X-Request-Channel").Required);
        Assert.Equal(
            "Requests left in this minute.",
            operation.Responses!["202"].Headers!["X-Rate-Remaining"].Description);
    }

    [Fact]
    public void A_header_is_documented_once_per_operation() =>
        Assert.Single(
            _document.Operation("/accounts/{accountId}", "PUT").Parameters!,
            parameter => parameter.Name == "If-Match");

    private sealed class HeaderOnlyThisTestKnows : IRequestHeaderMetadata
    {
        public string HeaderName => "X-Request-Channel";

        public bool IsRequired => false;

        public string Description => "The channel the request comes from.";
    }
}
