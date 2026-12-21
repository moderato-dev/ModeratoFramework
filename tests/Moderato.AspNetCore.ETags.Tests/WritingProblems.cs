using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ETags.Tests;

/// <summary>
/// Problems go through ASP.NET Core's <c>IProblemDetailsService</c>, so the ProblemDetails package can shape them.
/// </summary>
public sealed class WritingProblems
{
    [Fact]
    public async Task Goes_through_the_registered_problem_details_service()
    {
        await using var app = await TestApp.StartAsync(
            app => app.MapPut(
                "/accounts/{accountId:long}",
                (long accountId) => TypedResults.NoContent()).RequireIfMatch(),
            services => services.AddProblemDetails(options =>
                options.CustomizeProblemDetails = context => context.ProblemDetails.Extensions["customized"] = true));

        using var response = await app.SendAsync(HttpMethod.Put, "/accounts/1");

        var problem = await response.AssertProblemAsync(
            HttpStatusCode.PreconditionRequired,
            ETagProblemCodes.IfMatchRequired);
        Assert.True(problem.Extensions.ContainsKey("customized"));
    }
}
