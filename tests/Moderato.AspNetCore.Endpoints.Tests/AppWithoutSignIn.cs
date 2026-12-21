using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// An app without user sign-in (ADR-0036 none) still answers an endpoint that requires authorization: 401, not 500.
/// </summary>
public sealed class AppWithoutSignIn
{
    [Fact]
    public async Task An_anonymous_call_to_a_protected_endpoint_is_unauthorized_with_problem_details()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri("/protected", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task An_anonymous_call_to_an_anonymous_endpoint_is_ok()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri("/open", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_forbidden_result_is_forbidden_with_problem_details()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri("/forbid", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddProblemDetails();
        builder.Services.AddModeratoNoSignIn();
        builder.Services.AddAuthorization();
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/protected", () => "secret").RequireAuthorization();
        app.MapGet("/open", () => "hello").AllowAnonymous();
        app.MapGet("/forbid", () => Microsoft.AspNetCore.Http.Results.Forbid()).AllowAnonymous();
        await app.StartAsync();
        return app;
    }
}
