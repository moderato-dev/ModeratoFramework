using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ETags.Tests;

/// <summary>
/// The PATCH idiom: read the current values into the patch model, apply with tests, then call the handler (rules →
/// 422). The document binds from <c>application/json-patch+json</c> with the app's JSON options (typed IDs included).
/// </summary>
public sealed class PatchingThroughAnEndpoint : IAsyncLifetime
{
    private AccountPatch _stored = new() { Name = "Checking", Owner = new CustomerId(7) };
    private TestApp _app = null!;

    public async ValueTask InitializeAsync() => _app = await TestApp.StartAsync(
        app => app.MapPatch("/accounts/{accountId:long}", PatchAccountEndpoint));

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Applies_the_tested_replacements()
    {
        using var response = await PatchAsync("""
            [ { "op": "test", "path": "/owner", "value": 7 }, { "op": "replace", "path": "/owner", "value": 8 } ]
            """);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(new CustomerId(8), _stored.Owner);
    }

    [Fact]
    public async Task Answers_409_naming_the_fields_that_changed_meanwhile()
    {
        using var response = await PatchAsync("""
            [ { "op": "test", "path": "/name", "value": "Old" }, { "op": "replace", "path": "/name", "value": "Savings" } ]
            """);

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "patch.conflict");
        Assert.Equal(["/name"], problem.GetParameter<string[]>("fields")!);
        Assert.Equal("Checking", _stored.Name);
    }

    [Fact]
    public async Task Answers_400_for_a_replace_without_a_test()
    {
        using var response = await PatchAsync("""[ { "op": "replace", "path": "/name", "value": "Savings" } ]""");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "patch.invalid");
    }

    // One line per step: current values → patched copy → handler. The ProblemDetails package's factory replaces the
    // inline problems.
    private IResult PatchAccountEndpoint(long accountId, JsonPatchDocument<AccountPatch> patch) =>
        patch.ApplyWithTests(_stored).Match<IResult>(
            success: patched =>
            {
                _stored = patched;
                return TypedResults.Ok(patched);
            },
            failure: error => error switch
            {
                PatchConflictError e => Problem(StatusCodes.Status409Conflict, e.Code, new() { ["fields"] = e.Fields }),
                InvalidPatchError e => Problem(
                    StatusCodes.Status400BadRequest,
                    e.Code,
                    new() { ["path"] = e.Path, ["reason"] = e.Reason }),
            }
        );

    private static ProblemHttpResult Problem(int status, string code, Dictionary<string, object?> parameters) =>
        TypedResults.Problem(
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = code, ["parameters"] = parameters });

    private Task<HttpResponseMessage> PatchAsync(string json) =>
        _app.SendAsync(HttpMethod.Patch, "/accounts/1", request =>
            request.Content = new StringContent(json, Encoding.UTF8, "application/json-patch+json"));

    private sealed record AccountPatch
    {
        public required string Name { get; init; }

        public required CustomerId Owner { get; init; }
    }
}
