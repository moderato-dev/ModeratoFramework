using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Moderato.AspNetCore.MultiTenancy;

namespace Moderato.Hosting.Tests;

/// <summary>
/// <c>AddModeratoFrontend()</c>: the host serves the built web app (<c>Moderato:Frontend:Path</c>), its
/// <c>/config.json</c> with the environment from configuration (ADR-0054), and names the environment in the
/// <c>Moderato-Environment</c> header of every response, for a web app hosted apart.
/// </summary>
public sealed class ServingTheFrontend : IDisposable
{
    private const string Index = "<!doctype html><title>the app</title>";

    private static readonly string PathKey = Key(nameof(ModeratoFrontendOptions.Path));

    private readonly string _folder = Directory.CreateTempSubdirectory("moderato-frontend-").FullName;

    public ServingTheFrontend()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "assets"));
        File.WriteAllText(Path.Combine(_folder, "index.html"), Index);
        File.WriteAllText(Path.Combine(_folder, "config.json"), """{ "apiBaseUrl": "/", "idleTimeoutMinutes": 15 }""");
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static string Key(string option) => ConfigurationPath.Combine(ModeratoFrontendOptions.Section, option);

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path) =>
        client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

    private Task<Microsoft.AspNetCore.Builder.WebApplication> StartAsync(Dictionary<string, string?>? settings = null)
    {
        var all = new Dictionary<string, string?> { [PathKey] = _folder };
        foreach (var (key, value) in settings ?? [])
            all[key] = value;
        return TestHost.StartAsync(builder =>
        {
            builder.Services.AddModeratoTestAuthentication();
            builder.AddModeratoFrontend();
        }, settings: all);
    }

    private static async Task<JsonObject> ConfigOf(Microsoft.AspNetCore.Builder.WebApplication app)
    {
        using var response = await GetAsync(app.Client(), "/config.json");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoCache);
        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return JsonNode.Parse(json)!.AsObject();
    }

    [Fact]
    public async Task The_config_is_the_built_file_with_the_host_environment()
    {
        await using var app = await StartAsync();

        var config = await ConfigOf(app);

        Assert.Equal(15, config["idleTimeoutMinutes"]!.GetValue<int>());
        Assert.Equal("""{"name":"Testing"}""", config["environment"]!.ToJsonString());
    }

    [Fact]
    public async Task A_signed_in_user_without_a_tenant_reads_the_config()
    {
        await using var app = await TestHost.StartAsync(builder =>
        {
            builder.Services.AddModeratoTestAuthentication();
            builder.AddModeratoMultiTenancy();
            builder.AddModeratoFrontend();
        }, settings: new Dictionary<string, string?> { [PathKey] = _folder });

        using var response = await GetAsync(app.Client(userId: "u-1"), "/config.json");

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_environment_name_label_tone_and_banner_switch_come_from_configuration()
    {
        await using var app = await StartAsync(new()
        {
            [Key(nameof(ModeratoFrontendOptions.Environment))] = "Acceptance",
            [Key(nameof(ModeratoFrontendOptions.EnvironmentLabel))] = "ACC",
            [Key(nameof(ModeratoFrontendOptions.EnvironmentTone))] = "danger",
            [Key(nameof(ModeratoFrontendOptions.IsEnvironmentBannerShown))] = "false",
        });

        var config = await ConfigOf(app);

        Assert.Equal(
            """{"name":"Acceptance","label":"ACC","tone":"danger","isBannerShown":false}""",
            config["environment"]!.ToJsonString());
    }

    [Fact]
    public async Task An_unknown_tone_fails_at_start()
    {
        var start = () => StartAsync(new()
        {
            [Key(nameof(ModeratoFrontendOptions.EnvironmentTone))] = "pink",
        });

        await Assert.ThrowsAnyAsync<InvalidOperationException>(start);
    }

    [Fact]
    public async Task Every_response_names_the_environment_for_a_web_app_hosted_apart()
    {
        await using var app = await StartAsync();

        using var response = await GetAsync(app.Client(), "/api/shop/culture");

        var environment = response.Headers.GetValues(ModeratoFrontendExtensions.EnvironmentHeaderName);
        Assert.Equal("Testing", Assert.Single(environment));
    }

    [Fact]
    public async Task A_client_side_route_gets_the_app_and_an_API_path_keeps_its_404()
    {
        await using var app = await StartAsync();
        using var client = app.Client();

        using var route = await GetAsync(client, "/orders/42");
        using var api = await GetAsync(client, "/api/orders/42");

        Assert.Equal(Index, await route.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
    }

    [Fact]
    public async Task Without_a_build_the_host_serves_the_API_only_and_still_names_the_environment()
    {
        await using var app = await StartAsync(new() { [PathKey] = Path.Combine(_folder, "not-built") });
        using var client = app.Client();

        using var route = await GetAsync(client, "/orders/42");

        Assert.Equal(HttpStatusCode.NotFound, route.StatusCode);
        Assert.True(route.Headers.Contains(ModeratoFrontendExtensions.EnvironmentHeaderName));
    }
}
