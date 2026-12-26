using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Testing.Integration;

namespace Moderato.Idempotency.AspNetCore.Tests;

/// <summary>
/// <c>AddModeratoIdempotency()</c> registers the translations of its problems (en, nl, fr, de): with Moderato Problem
/// Details they get the shape of a business error; without it they stay as written.
/// </summary>
public sealed class TranslatingProblems
{
    [Fact]
    public async Task Translates_a_missing_key_in_the_request_language()
    {
        await using var app = await StartAsync(isModeratoProblemDetails: true);

        using var response = await PostAsync(app);

        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, IdempotencyProblemCodes.KeyMissing);
        Assert.Equal("Dit verzoek vereist een Idempotency-Key-header.", problem.Detail);
        Assert.Equal(IdempotencyProblemCodes.KeyMissing, problem.Extensions["messageKey"]?.ToString());
    }

    [Fact]
    public async Task Links_to_the_error_documentation_of_the_app_when_it_has_one()
    {
        await using var app = await StartAsync(
            isModeratoProblemDetails: true,
            new Uri("https://docs.example.com/errors/"));

        using var response = await PostAsync(app);

        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, IdempotencyProblemCodes.KeyMissing);
        Assert.Equal("https://docs.example.com/errors/idempotency.key-missing", problem.Type);
        Assert.Equal([$"<{problem.Type}>; rel=\"describedby\""], response.Headers.GetValues("Link"));
    }

    [Fact]
    public async Task Leaves_the_problem_as_written_without_Moderato_problem_details()
    {
        await using var app = await StartAsync(isModeratoProblemDetails: false);

        using var response = await PostAsync(app);

        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, IdempotencyProblemCodes.KeyMissing);
        Assert.Equal("This request requires an Idempotency-Key header.", problem.Detail);
        Assert.False(problem.Extensions.ContainsKey("messageKey"));
    }

    private static async Task<WebApplication> StartAsync(bool isModeratoProblemDetails, Uri? errorDocs = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        if (isModeratoProblemDetails)
            builder.Services.AddModeratoProblemDetails(options => options.ErrorTypeBaseUri = errorDocs);
        else
            builder.Services.AddProblemDetails();
        builder.Services.AddModeratoIdempotency().AddInMemoryIdempotencyStore();

        var app = builder.Build();
        app.UseRequestLocalization(
            options => options.SetDefaultCulture("en").AddSupportedCultures("en", "nl").AddSupportedUICultures(
                "en",
                "nl"));
        app.UseModeratoIdempotency();
        app.MapPost("/accounts", () => TypedResults.Created()).RequireIdempotencyKey();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static async Task<HttpResponseMessage> PostAsync(WebApplication app)
    {
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/accounts", UriKind.Relative));
        request.Headers.AcceptLanguage.ParseAdd("nl");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
