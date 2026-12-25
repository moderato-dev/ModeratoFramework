using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures;
using Moderato.AspNetCore.ProblemDetails;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// The input of <c>ApiConventions.ETagResponsesCarryAVersion</c>: every response with an ETag and whether its body has
/// an integer <c>version</c>.
/// </summary>
public sealed class CheckingETagVersions : IAsyncLifetime
{
    private WebApplication _app = null!;
    private IReadOnlyList<OpenApiETagResponse> _responses = [];

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddOpenApi("v1");
        builder.Services.AddModeratoOpenApi();
        _app = builder.Build();
        _app.MapGetAndHead(
            "/accounts/{accountId:long}",
            (long accountId) => TypedResults.Ok(new Account("Savings", 3))).ProducesETag();
        _app.MapGetAndHead(
            "/customers/{customerId:long}",
            (long customerId) => TypedResults.Ok(new Customer("Ada"))).ProducesETag();
        _app.MapGetAndHead(
            "/orders/{orderId:long}",
            (long orderId) => TypedResults.Ok(new Order("a", 1L))).ProducesETag();
        _app.MapGetAndHead(
            "/tickets/{ticketId:long}",
            (long ticketId) => TypedResults.Ok(new Ticket("a", 1))).ProducesETag();
        _app.MapGetAndHead("/seats/{seatId:long}", (long seatId) => TypedResults.Ok(new Seat("a", "1"))).ProducesETag();
        _app.MapPost(
            "/refunds",
            Results<Ok<Account>, Created<Customer>> () => TypedResults.Ok(new Account("a", 1))).ProducesETag();
        _app.MapGet("/lines", () => TypedResults.Ok(new[] { new Account("a", 1) })).ProducesEditableItems();
        _app.MapGet("/pages", () => TypedResults.Ok(new Page([new Customer("a")]))).ProducesEditableItems();
        _app.MapGet("/plain-lines", () => TypedResults.Ok(new[] { new Customer("a") }));
        _app.MapGet("/branches/{branchId:long}", (long branchId) => TypedResults.Ok(new Customer("Main")));
        await _app.StartAsync(TestContext.Current.CancellationToken);
        _responses = OpenApiDocuments.ETagResponses(await _app.DocumentAsync());
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public void A_body_with_an_integer_version_is_recognised() =>
        Assert.Contains(new OpenApiETagResponse("GET /accounts/{accountId} 200", HasVersion: true), _responses);

    [Fact]
    public void A_body_without_a_version_is_listed_without_a_version() =>
        Assert.Contains(new OpenApiETagResponse("GET /customers/{customerId} 200", HasVersion: false), _responses);

    [Theory]
    [InlineData("GET /orders/{orderId} 200", true)]
    [InlineData("GET /tickets/{ticketId} 200", true)]
    [InlineData("GET /seats/{seatId} 200", false)]
    public void The_type_of_the_version_decides(string operation, bool hasVersion) =>
        Assert.Contains(new OpenApiETagResponse(operation, hasVersion), _responses);

    [Fact]
    public void Every_response_is_judged_on_its_own() =>
        Assert.Equal(
            [new OpenApiETagResponse("POST /refunds 200", true), new OpenApiETagResponse("POST /refunds 201", false)],
            _responses.Where(response => response.Operation.StartsWith("POST /refunds", StringComparison.Ordinal)));

    [Fact]
    public void Responses_without_an_ETag_are_not_listed() =>
        Assert.DoesNotContain(
            _responses,
            response => response.Operation.Contains("branches", StringComparison.Ordinal));

    [Fact]
    public void An_editable_list_is_judged_on_its_items() =>
        Assert.Contains(new OpenApiETagResponse("GET /lines 200 items", HasVersion: true), _responses);

    [Fact]
    public void The_items_of_a_paged_result_are_judged_too() =>
        Assert.Contains(new OpenApiETagResponse("GET /pages 200 items", HasVersion: false), _responses);

    [Fact]
    public void A_list_that_does_not_declare_editable_items_is_not_listed() =>
        Assert.DoesNotContain(
            _responses,
            response => response.Operation.Contains("plain-lines", StringComparison.Ordinal));

    private sealed record Page(Customer[] Items);

    private sealed record Account(string Name, int Version);

    private sealed record Order(string Name, long Version);

    private sealed record Ticket(string Name, int? Version);

    private sealed record Seat(string Name, string Version);

    private sealed record Customer(string Name);
}
