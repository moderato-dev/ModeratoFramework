using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Hosting;

namespace Moderato.AspNetCore.Mcp.Tests;

// The app with its web app, and an MCP endpoint on "/" of a host of its own.
public sealed class KeepingTheStartPage : IDisposable
{
    private const string Page = "<html>the start page</html>";
    private readonly DirectoryInfo _webApp = Directory.CreateTempSubdirectory("moderato-mcp-");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _webApp.Delete(recursive: true);

    [Theory]
    [InlineData("http://www.example.com/")]
    [InlineData("http://www.example.com/t/acme/")]
    [InlineData("http://www.example.com/t/acme")]
    public async Task The_other_hosts_show_the_start_page(string address)
    {
        await using var app = await StartAsync();
        using var client = app.CreateHttpClient(userId: null);

        Assert.Equal(Page, await client.GetStringAsync(new Uri(address), Cancel));
    }

    [Theory]
    [InlineData("POST", "http://www.example.com/")]
    [InlineData("POST", "http://www.example.com/t/acme/")]
    [InlineData("OPTIONS", "http://www.example.com/")]
    [InlineData("OPTIONS", "http://www.example.com/t/acme/")]
    public async Task The_other_hosts_answer_other_methods_as_without_the_endpoint(string method, string address)
    {
        await using var app = await StartAsync();

        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(app, method, address));
    }

    [Theory]
    [InlineData("POST", "http://mcp.example.com/", HttpStatusCode.Unauthorized)]
    [InlineData("POST", "http://mcp.example.com/t/acme/", HttpStatusCode.Unauthorized)]
    [InlineData("GET", "http://mcp.example.com/", HttpStatusCode.MethodNotAllowed)]
    [InlineData("OPTIONS", "http://mcp.example.com/", HttpStatusCode.MethodNotAllowed)]
    public async Task Its_own_host_answers_as_mcp_asks(string method, string address, HttpStatusCode expected)
    {
        await using var app = await StartAsync();

        Assert.Equal(expected, await StatusAsync(app, method, address));
    }

    private static async Task<HttpStatusCode> StatusAsync(TestApp app, string method, string address)
    {
        using var client = app.CreateHttpClient(userId: null);
        using var request = new HttpRequestMessage(new HttpMethod(method), address);
        if (method == "POST")
            request.Content = JsonContent.Create(new { });
        using var response = await client.SendAsync(request, Cancel);
        return response.StatusCode;
    }

    private async Task<TestApp> StartAsync()
    {
        await File.WriteAllTextAsync(Path.Combine(_webApp.FullName, "index.html"), Page, Cancel);
        return await TestApp.StartAsync(
            app =>
            {
                app.UseModeratoFrontend();
                app.MapModeratoMcp("/", mcp => mcp.AddModules()).RequireHost("mcp.example.com");
            },
            builder =>
            {
                builder.AddModeratoFrontend();
                builder.Services.Configure<ModeratoFrontendOptions>(options => options.Path = _webApp.FullName);
            },
            tenants => tenants.UsePath("/t/{tenant}"));
    }
}
