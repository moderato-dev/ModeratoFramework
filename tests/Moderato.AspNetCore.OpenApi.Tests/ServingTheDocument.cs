using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// <c>MapModeratoOpenApi</c>: the document for client generation (as built in process, plus the request's server) and
/// the Scalar UI for people.
/// </summary>
public sealed partial class ServingTheDocument : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync();
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task The_document_is_served_as_json()
    {
        using var response = await _client.GetAsync(
            new Uri("/openapi/v1.json", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        using var served = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var built = JsonDocument.Parse(
            await OpenApiDocuments.GetJsonAsync(
                _app.Services,
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(
            built.RootElement.GetProperty("paths").GetRawText(),
            served.RootElement.GetProperty("paths").GetRawText());
        Assert.Equal(
            built.RootElement.GetProperty("components").GetRawText(),
            served.RootElement.GetProperty("components").GetRawText());
    }

    [Fact]
    public async Task The_scalar_ui_is_served()
    {
        using var response = await _client.GetAsync(
            new Uri("/scalar/v1", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task The_scalar_ui_sends_a_policy_that_runs_its_own_scripts_and_no_other_inline_script()
    {
        using var response = await _client.GetAsync(
            new Uri("/scalar/v1", UriKind.Relative),
            TestContext.Current.CancellationToken);

        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var scripts = ScriptTag().Matches(html).Select(match => match.Value).ToList();
        var nonce = Nonce().Match(policy).Groups[1].Value;
        Assert.NotEmpty(nonce);
        Assert.NotEmpty(scripts);
        Assert.All(scripts, script => Assert.Contains($"nonce=\"{nonce}\"", script, StringComparison.Ordinal));
        Assert.Contains("frame-ancestors 'none'", policy, StringComparison.Ordinal);
        Assert.DoesNotContain("script-src 'unsafe-inline'", policy, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_scalar_page_has_its_own_nonce()
    {
        var first = await PolicyOfAsync("/scalar/v1");
        var second = await PolicyOfAsync("/scalar/v1");

        Assert.NotEqual(Nonce().Match(first!).Value, Nonce().Match(second!).Value);
    }

    [Fact]
    public async Task The_document_keeps_the_policy_of_the_host() =>
        Assert.Null(await PolicyOfAsync("/openapi/v1.json"));

    private async Task<string?> PolicyOfAsync(string path)
    {
        using var response = await _client.GetAsync(
            new Uri(path, UriKind.Relative),
            TestContext.Current.CancellationToken);
        return response.Headers.TryGetValues("Content-Security-Policy", out var policies) ? policies.Single() : null;
    }

    [GeneratedRegex("<script[^>]*>")]
    private static partial Regex ScriptTag();

    [GeneratedRegex("'nonce-([^']+)'")]
    private static partial Regex Nonce();
}
