using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Hosting.Tests;

/// <summary>
/// <c>AddModeratoFrontend()</c>: the host serves the built web app (<c>Moderato:Frontend:Path</c>), its
/// <c>/config.json</c> with the environment from configuration (ADR-0054), and names the environment in the
/// <c>Moderato-Environment</c> header of every response, for a web app hosted apart.
/// </summary>
public sealed class ServingTheFrontend : IDisposable
{
    private const string Index = "<!doctype html><title>the app</title>";

    private const string AccountPage = "<!doctype html><title>sign in</title>";

    private static readonly string PathKey = Key(nameof(ModeratoFrontendOptions.Path));

    private readonly string _folder = Directory.CreateTempSubdirectory("moderato-frontend-").FullName;

    public ServingTheFrontend()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "assets"));
        File.WriteAllText(Path.Combine(_folder, "index.html"), Index);
        File.WriteAllText(Path.Combine(_folder, "config.json"), """{ "apiBaseUrl": "/", "supportPhone": "112" }""");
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

        Assert.Equal("112", config["supportPhone"]!.GetValue<string>());
        Assert.Equal("""{"name":"Testing"}""", config["environment"]!.ToJsonString());
    }

    [Fact]
    public async Task A_signed_in_user_without_a_tenant_reads_the_config()
    {
        await using var app = await TestHost.StartAsync(builder =>
        {
            builder.Services.AddModeratoTestAuthentication();
            builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
            builder.AddModeratoFrontend();
        }, settings: new Dictionary<string, string?> { [PathKey] = _folder });

        using var response = await GetAsync(app.Client(userId: "u-1"), "/config.json");

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task With_the_tenant_in_the_path_the_config_has_its_format_and_pages_are_served_under_it()
    {
        await using var app = await TestHost.StartAsync(builder =>
        {
            builder.Services.AddModeratoTestAuthentication();
            builder.AddModeratoMultiTenancy(tenants => tenants.UsePath("/org/{tenant}"));
            builder.AddModeratoFrontend();
        }, settings: new Dictionary<string, string?> { [PathKey] = _folder });

        using var page = await GetAsync(app.Client(), "/org/acme/orders/1");
        using var api = await GetAsync(app.Client(userId: "ann", tenantId: TestTenants.Acme), "/org/acme/api/shop/me");
        using var unknown = await GetAsync(app.Client(), "/org/nowhere/orders/1");

        Assert.Equal("/org/{tenant}", (await ConfigOf(app))["tenantPath"]!.GetValue<string>());
        await page.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal("text/html", page.Content.Headers.ContentType!.MediaType);
        await api.AssertStatusAsync(HttpStatusCode.OK);
        await unknown.AssertStatusAsync(HttpStatusCode.NotFound);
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
        using var connect = await GetAsync(client, "/connect/authorize");

        Assert.Equal(Index, await route.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, connect.StatusCode);
    }

    [Theory]
    [InlineData("/account?returnUrl=%2F")]
    [InlineData("/sign-in-refused")]
    [InlineData("/account/connect-refused?error=invalid_request")]
    [InlineData("/account/forgot-password")]
    [InlineData("/account/accept-invitation")]
    [InlineData("/account/reset-password?userId=1&token=2")]
    [InlineData("/account/confirm-email")]
    [InlineData("/account/index.html")]
    public async Task The_sign_in_pages_run_only_the_scripts_of_their_build_and_are_never_kept_or_framed(string path)
    {
        BuildAccountPages();
        await using var app = await StartAsync();

        using var response = await GetAsync(app.Client(), path);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(AccountPage, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(response.Headers.CacheControl?.NoStore);
        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy")).Split("; ");
        Assert.Contains("default-src 'none'", policy);
        Assert.Contains("script-src 'sha256-one=' 'sha256-two='", policy);
        Assert.Contains("form-action 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
    }

    [Fact]
    public async Task The_sign_in_pages_are_served_under_the_path_of_a_tenant_and_to_a_user_without_one()
    {
        BuildAccountPages();
        await using var app = await TestHost.StartAsync(builder =>
        {
            builder.Services.AddModeratoTestAuthentication();
            builder.AddModeratoMultiTenancy(tenants => tenants.UsePath("/org/{tenant}"));
            builder.AddModeratoFrontend();
        }, settings: new Dictionary<string, string?> { [PathKey] = _folder });

        using var ofTenant = await GetAsync(app.Client(), "/org/acme/account");
        using var withoutTenant = await GetAsync(app.Client(userId: "u-1"), "/account");

        Assert.Equal(AccountPage, await ofTenant.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        await withoutTenant.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Without_a_sign_in_bundle_its_address_is_not_the_app()
    {
        await using var app = await StartAsync();

        using var response = await GetAsync(app.Client(), "/account");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_user_or_address_at_the_limit_still_loads_the_web_app()
    {
        BuildAccountPages();
        var perUser = ConfigurationPath.Combine(RateLimitSettings.Section, nameof(RateLimitSettings.RequestsPerUser));
        await using var app = await StartAsync(new() { [perUser] = "1" });
        using var ada = app.Client("ada");
        using var visitor = app.Client();

        foreach (var client in new[] { ada, visitor })
        {
            using var counted = await GetAsync(client, "/api/shop/culture");
            using var refused = await GetAsync(client, "/api/shop/culture");
            await refused.AssertStatusAsync(HttpStatusCode.TooManyRequests);
            foreach (var path in new[] { "/", "/config.json", "/account", "/sign-in-refused" })
            {
                using var file = await GetAsync(client, path);
                await file.AssertStatusAsync(HttpStatusCode.OK);
            }
        }
    }

    private void BuildAccountPages()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "account")).FullName;
        File.WriteAllText(Path.Combine(folder, "index.html"), AccountPage);
        File.WriteAllText(Path.Combine(folder, "script-hashes.json"), """["sha256-one=","sha256-two="]""");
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

    [Fact]
    public async Task Without_a_build_the_host_still_serves_the_config_with_the_paths_it_knows()
    {
        await using var app = await TestHost.StartAsync(builder =>
        {
            builder.Services.AddModeratoTestAuthentication();
            builder.AddModeratoMultiTenancy(tenants => tenants.UsePath("/org/{tenant}"));
            builder.AddModeratoFrontend();
        }, settings: new Dictionary<string, string?> { [PathKey] = Path.Combine(_folder, "not-built") });

        var config = await ConfigOf(app);

        Assert.Equal("/org/{tenant}", config["tenantPath"]!.GetValue<string>());
        Assert.Equal("""{"name":"Testing"}""", config["environment"]!.ToJsonString());
    }
}
