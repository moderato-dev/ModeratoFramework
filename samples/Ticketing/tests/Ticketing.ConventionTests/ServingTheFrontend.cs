using System.Net;
using Microsoft.Extensions.Configuration;
using Moderato.Hosting;

namespace Ticketing.ConventionTests;

/// <summary>
/// The host serves the built web app (<c>src/web/dist</c>, <c>Moderato:Frontend:Path</c>): files, and <c>index.html</c>
/// for every GET outside <c>/api</c> and the host's own paths (a client-side route). Those paths and missing built
/// files keep their 404. Each test points the host at its own folder.
/// </summary>
public sealed class ServingTheFrontend : IDisposable
{
    private const string Index = "<!doctype html><title>the app</title>";

    private static readonly string FrontendPath =
        ConfigurationPath.Combine(ModeratoFrontendOptions.Section, nameof(ModeratoFrontendOptions.Path));

    private readonly string _folder = Directory.CreateTempSubdirectory("moderato-frontend-").FullName;

    public ServingTheFrontend()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "assets"));
        File.WriteAllText(Path.Combine(_folder, "index.html"), Index);
        File.WriteAllText(Path.Combine(_folder, "assets", "index-abc123.js"), "console.log('app');");
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private HttpClient Client(AppHost host, string accept)
    {
        var client = host.WithSetting(FrontendPath, _folder).CreateClient();
        client.DefaultRequestHeaders.Accept.ParseAdd(accept);
        return client;
    }

    [Fact]
    public async Task A_browser_navigation_to_a_client_side_route_gets_the_app()
    {
        using var host = new AppHost();
        using var client = Client(host, "text/html");

        using var response = await client.GetAsync(
            new Uri("/orders/42?tab=history", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Index, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task Built_files_are_served_and_cached_for_good()
    {
        using var host = new AppHost();
        using var client = Client(host, "*/*");

        using var response = await client.GetAsync(
            new Uri("/assets/index-abc123.js", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromDays(365), response.Headers.CacheControl?.MaxAge);
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("*/*")]
    public async Task Any_GET_outside_the_API_gets_the_app_whatever_it_accepts(string accept)
    {
        using var host = new AppHost();
        using var client = Client(host, accept);

        using var response = await client.GetAsync(
            new Uri("/orders/42", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Index, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("/api/orders/42")]
    [InlineData("/assets/missing.js")]
    public async Task An_unknown_API_path_or_a_missing_built_file_stays_a_404_even_for_a_browser(string path)
    {
        using var host = new AppHost();
        using var client = Client(host, "text/html");

        using var response = await client.GetAsync(
            new Uri(path, UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual(Index, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_unknown_API_path_asked_for_JSON_gets_a_problem_404()
    {
        using var host = new AppHost();
        using var client = Client(host, "application/json");

        using var response = await client.GetAsync(
            new Uri("/api/orders/42", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/bff/unknown")]
    [InlineData("/health/unknown")]
    [InlineData("/openapi/unknown.json")]
    [InlineData("/.well-known/openid-configuration")]
    public async Task The_hosts_own_paths_are_never_the_app(string path)
    {
        using var host = new AppHost();
        using var client = Client(host, "text/html");

        using var response = await client.GetAsync(
            new Uri(path, UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Without_a_build_the_host_serves_the_API_only()
    {
        using var host = new AppHost();
        using var client = host.WithSetting(FrontendPath, Path.Combine(_folder, "not-built")).CreateClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html");

        using var response = await client.GetAsync(
            new Uri("/orders/42", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_security_policy_lets_the_app_load_its_own_scripts_and_styles()
    {
        using var host = new AppHost();
        using var client = Client(host, "text/html");

        using var response = await client.GetAsync(
            new Uri("/orders", UriKind.Relative),
            TestContext.Current.CancellationToken);

        var policy = string.Join(";", response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("script-src 'self'", policy, StringComparison.Ordinal);
        Assert.Contains("style-src 'self'", policy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", policy, StringComparison.Ordinal);
    }
}
