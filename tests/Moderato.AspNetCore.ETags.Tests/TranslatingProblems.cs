using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ETags.Tests;

/// <summary>
/// <c>AddModeratoETags()</c> registers the translations of its problems (en, nl, fr, de): with Moderato Problem Details
/// they get the shape of a business error; without it they stay as written.
/// </summary>
public sealed class TranslatingProblems
{
    [Fact]
    public async Task Translates_a_missing_If_Match_in_the_request_language()
    {
        await using var app = await StartAsync(isModeratoProblemDetails: true);

        using var response = await SendAsync(app, HttpMethod.Put, "/accounts/1");

        var problem = await response.AssertProblemAsync(
            HttpStatusCode.PreconditionRequired,
            ETagProblemCodes.IfMatchRequired);
        Assert.Equal(
            "Deze wijziging vereist If-Match met de ETag van de versie waarop ze gebaseerd is.",
            problem.Detail);
        Assert.Equal(ETagProblemCodes.IfMatchRequired, problem.Extensions["messageKey"]?.ToString());
    }

    [Fact]
    public async Task Translates_a_stale_version_with_both_versions()
    {
        await using var app = await StartAsync(isModeratoProblemDetails: true);

        using var response = await SendAsync(app, HttpMethod.Get, "/stale");

        var problem = await response.AssertProblemAsync(HttpStatusCode.PreconditionFailed, "concurrency.stale-version");
        Assert.Equal(
            "Deze gegevens zijn gewijzigd sinds u ze las (u stuurde versie 2, de huidige versie is 3). Laad ze opnieuw "
            + "en probeer het nog eens.",
            problem.Detail);
        Assert.Equal(3, problem.GetParameter<long>("actual"));
    }

    [Fact]
    public async Task Translates_a_patch_conflict_naming_the_fields()
    {
        await using var app = await StartAsync(isModeratoProblemDetails: true);

        using var response = await SendAsync(app, HttpMethod.Get, "/conflict");

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "patch.conflict");
        Assert.Equal(
            "Iemand anders heeft /name, /branch intussen gewijzigd. Laad opnieuw en probeer het nog eens.",
            problem.Detail);
        Assert.Equal(["/name", "/branch"], problem.GetParameter<string[]>("fields")!);
    }

    [Fact]
    public async Task Translates_an_invalid_patch_by_its_reason()
    {
        await using var app = await StartAsync(isModeratoProblemDetails: true);

        using var response = await SendAsync(app, HttpMethod.Get, "/invalid");

        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, "patch.invalid");
        Assert.Equal("Voeg een test van /name toe voordat u het vervangt.", problem.Detail);
    }

    [Fact]
    public async Task Leaves_the_problem_as_written_without_Moderato_problem_details()
    {
        await using var app = await StartAsync(isModeratoProblemDetails: false);

        using var response = await SendAsync(app, HttpMethod.Put, "/accounts/1");

        var problem = await response.AssertProblemAsync(
            HttpStatusCode.PreconditionRequired,
            ETagProblemCodes.IfMatchRequired);
        Assert.Equal("This change requires If-Match with the ETag of the version it is based on.", problem.Detail);
        Assert.False(problem.Extensions.ContainsKey("messageKey"));
    }

    private static async Task<WebApplication> StartAsync(bool isModeratoProblemDetails)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        if (isModeratoProblemDetails)
            builder.Services.AddModeratoProblemDetails();
        else
            builder.Services.AddProblemDetails();
        builder.Services.AddModeratoETags();

        var app = builder.Build();
        app.UseRequestLocalization(
            options => options.SetDefaultCulture("en").AddSupportedCultures("en", "nl").AddSupportedUICultures(
                "en",
                "nl"));
        app.MapPut("/accounts/{accountId:long}", (long accountId) => TypedResults.NoContent()).RequireIfMatch();
        if (isModeratoProblemDetails)
        {
            app.MapGet(
                "/stale",
                (IProblemFactory problems) => problems.Create(
                    new StaleVersionError(Expected: 2, Actual: 3),
                    StatusCodes.Status412PreconditionFailed));
            app.MapGet(
                "/conflict",
                (IProblemFactory problems) => problems.Create(
                    new PatchConflictError(["/name", "/branch"]),
                    StatusCodes.Status409Conflict));
            app.MapGet("/invalid", (IProblemFactory problems) =>
                problems.Create(
                    new InvalidPatchError("/name", InvalidPatchError.TestMissing),
                    StatusCodes.Status400BadRequest));
        }

        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static async Task<HttpResponseMessage> SendAsync(WebApplication app, HttpMethod method, string uri)
    {
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(method, new Uri(uri, UriKind.Relative));
        request.Headers.AcceptLanguage.ParseAdd("nl");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
