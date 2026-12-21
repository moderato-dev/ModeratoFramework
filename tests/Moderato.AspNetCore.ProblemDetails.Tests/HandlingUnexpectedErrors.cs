using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary>
/// An exception is a bug or an outage: the client gets a generic 500 with a trace id, never the message.
/// </summary>
public sealed class HandlingUnexpectedErrors
{
    private const string Secret = "connection string with password=hunter2";

    [Fact]
    public async Task Exception_is_a_generic_500_with_only_a_trace_id()
    {
        await using var app = await StartAsync("Production");
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri("/boom", UriKind.Relative),
            TestContext.Current.CancellationToken);

        var problem = await response.AssertProblemAsync(HttpStatusCode.InternalServerError);
        Assert.False(string.IsNullOrEmpty(problem.GetTraceId()));
        using var body = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            ["type", "title", "status", "traceId"],
            body.RootElement.EnumerateObject().Select(member => member.Name));
    }

    [Fact]
    public async Task Exception_message_never_leaves_the_server_outside_development()
    {
        await using var app = await StartAsync("Staging");
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri("/boom", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.DoesNotContain(
            "hunter2",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Development_adds_the_exception_for_the_developer()
    {
        await using var app = await StartAsync("Development");
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri("/boom", UriKind.Relative),
            TestContext.Current.CancellationToken);

        var problem = await response.AssertProblemAsync(HttpStatusCode.InternalServerError);
        var exception = Assert.IsType<JsonElement>(problem.Extensions["exception"]);
        Assert.Equal(Secret, exception.GetProperty("message").GetString());
        Assert.Equal(typeof(InvalidOperationException).FullName, exception.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Bad_request_exception_keeps_its_status()
    {
        await using var app = await StartAsync("Production");
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri("/bad-request", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest);
    }

    private static Task<WebApplication> StartAsync(string environment) =>
        BankingApi.StartAsync(
            app =>
            {
                app.MapGet("/boom", IResult () => throw new InvalidOperationException(Secret));
                app.MapGet(
                    "/bad-request",
                    IResult () => throw new BadHttpRequestException(
                        "Unreadable header",
                        StatusCodes.Status400BadRequest));
            },
            environment);
}
