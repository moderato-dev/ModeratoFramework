using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// <c>MapModeratoOpenApi</c>: the document for client generation (as built in process, plus the request's server) and
/// the Scalar UI for people.
/// </summary>
public sealed class ServingTheDocument : IAsyncLifetime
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
}
