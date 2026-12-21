using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// System.Text.Json leaves an absent member <c>default</c> without calling its converter, so a value object would slip
/// through unvalidated. <c>AddModeratoEndpoints</c> respects required constructor parameters and nullable annotations
/// (ADR-0042).
/// </summary>
public sealed class RequiringContractMembers : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync(
            map: app => app.MapPost("/notes", (NoteRequest request) => TypedResults.Ok(request)).AllowAnonymous());
        _client = _app.ClientWith();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Theory]
    [InlineData("""{"text":"hi","author":"Ada"}""", HttpStatusCode.OK)]
    [InlineData("""{"text":"hi"}""", HttpStatusCode.OK)]
    [InlineData("""{"author":"Ada"}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"text":null}""", HttpStatusCode.BadRequest)]
    public async Task A_missing_or_null_non_nullable_member_is_a_400(string json, HttpStatusCode expected)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await _client.PostAsync(
            new Uri("/notes", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }
}

public sealed record NoteRequest(string Text, string? Author = null);
