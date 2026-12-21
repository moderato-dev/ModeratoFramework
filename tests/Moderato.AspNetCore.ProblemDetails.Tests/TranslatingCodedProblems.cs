using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary>
/// Problems that other packages write with only a <c>code</c> (and optional <c>parameters</c>) through ASP.NET Core's
/// <c>IProblemDetailsService</c> get the shape of a business error: translated <c>detail</c>, <c>messageKey</c>,
/// <c>parameters</c>, <c>type</c>. Those packages never reference this one. A middleware writes them too (tenant
/// resolution, idempotency): request localization runs before it, so they are answered in the caller's language.
/// </summary>
public sealed class TranslatingCodedProblems : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync(app =>
        {
            app.MapGet("/coded", () => TypedResults.Problem(
                detail: "Customer 7 is blocked (package text).",
                statusCode: StatusCodes.Status422UnprocessableEntity,
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = "customers.blocked",
                    ["parameters"] = new Dictionary<string, object?> { ["customerId"] = 7 }
                }));
            app.MapGet("/untranslated", () => TypedResults.Problem(
                detail: "Kept as written.",
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?> { ["code"] = "tests.not-translated" }));
            app.MapGet(
                "/uncoded",
                () => TypedResults.Problem(detail: "No code.", statusCode: StatusCodes.Status409Conflict));
        }, pipeline: app => app.Use(WriteACodedProblemFromAMiddlewareAsync));
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Translates_the_detail_of_a_coded_problem_in_the_request_culture()
    {
        using var response = await GetAsync("/coded", "nl");

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "customers.blocked");
        Assert.Equal("Klant 7 is geblokkeerd.", problem.Detail);
        Assert.Equal("customers.blocked", problem.Extensions["messageKey"]?.ToString());
        Assert.Equal(7, problem.GetParameter<int>("customerId"));
        Assert.False(string.IsNullOrEmpty(problem.GetTraceId()));
    }

    [Fact]
    public async Task Translates_a_coded_problem_written_by_a_middleware_in_the_parent_culture()
    {
        using var response = await GetAsync(MiddlewarePath, "nl-BE");

        var problem = await response.AssertProblemAsync(HttpStatusCode.Forbidden, "customers.blocked");
        Assert.Equal("Klant 7 is geblokkeerd.", problem.Detail);
    }

    [Fact]
    public async Task Links_the_type_of_a_coded_problem_to_the_error_documentation()
    {
        using var response = await GetAsync("/coded", "en");

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "customers.blocked");
        Assert.Equal(BankingApi.ErrorDocs + "customers.blocked", problem.Type);
    }

    [Fact]
    public async Task Keeps_the_written_detail_when_the_code_has_no_translation()
    {
        using var response = await GetAsync("/untranslated", "nl");

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "tests.not-translated");
        Assert.Equal("Kept as written.", problem.Detail);
        Assert.Equal("tests.not-translated", problem.Extensions["messageKey"]?.ToString());
    }

    [Fact]
    public async Task Leaves_a_problem_without_a_code_alone()
    {
        using var response = await GetAsync("/uncoded", "nl");

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal("No code.", problem.Detail);
        Assert.False(problem.Extensions.ContainsKey("messageKey"));
    }

    private const string MiddlewarePath = "/middleware";

    // Like tenant resolution and idempotency: a middleware before the endpoints answers through IProblemDetailsService.
    private static async Task WriteACodedProblemFromAMiddlewareAsync(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Path != MiddlewarePath)
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails =
            {
                Status = StatusCodes.Status403Forbidden,
                Detail = "Customer 7 is blocked (package text).",
                Extensions = {
                    ["code"] = "customers.blocked",
                    ["parameters"] = new Dictionary<string, object?> { ["customerId"] = 7 }
                },
            },
        });
    }

    private async Task<HttpResponseMessage> GetAsync(string uri, string language)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(uri, UriKind.Relative));
        request.Headers.AcceptLanguage.ParseAdd(language);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
