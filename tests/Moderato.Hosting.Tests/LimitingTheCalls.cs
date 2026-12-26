using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.ServiceDefaults;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Hosting.Tests;

public sealed class LimitingTheCalls
{
    private const string PerUser = nameof(RateLimitSettings.RequestsPerUser);
    private const string PerApplication = nameof(RateLimitSettings.RequestsPerApplication);
    private const string ClientHeader = "Test-Client-Id";
    private const string Me = "/api/shop/me";
    private const string Anonymous = "/api/shop/culture";

    [Fact]
    public async Task A_host_that_does_not_choose_how_to_count_does_not_start()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.AddModeratoDefaults(TestHost.Cultures);
        await using var app = builder.Build();

        Assert.Contains(
            "AddModeratoRateLimits",
            Assert.Throws<InvalidOperationException>(() => app.UseModerato()).Message,
            StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => builder.AddModeratoRateLimits(_ => { }));
        Assert.Throws<InvalidOperationException>(
            () => builder.AddModeratoRateLimits(limits => limits.CountPerServer().LeaveToGateway()));
    }

    [Fact]
    public async Task A_call_over_the_limit_gets_429_with_Retry_After_and_a_problem()
    {
        await using var app = await StartAsync((PerUser, 1));
        using var client = app.Client("ada", TestTenants.Acme);
        Assert.Equal([200, 429], await CallAsync(client, Me, times: 2));

        using var refused = await client.GetAsync(
            new Uri(Me, UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.InRange(refused.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Each_user_has_an_own_limit_also_behind_one_address()
    {
        await using var app = await StartAsync((PerUser, 1));
        using var ada = app.Client("ada", TestTenants.Acme);
        using var bea = app.Client("bea", TestTenants.Acme);

        Assert.Equal([200, 429], await CallAsync(ada, Me, times: 2));
        Assert.Equal([200], await CallAsync(bea, Me));
    }

    [Fact]
    public async Task Without_sign_in_an_address_has_one_limit()
    {
        await using var app = await StartAsync((PerUser, 1));
        using var first = app.Client();
        using var second = app.Client();

        Assert.Equal([200], await CallAsync(first, Anonymous));
        Assert.Equal([429], await CallAsync(second, Anonymous));
    }

    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", 429)]
    [InlineData("93.184.215.14", "::ffff:93.184.215.14", 429)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", 200)]
    public async Task Without_sign_in_the_addresses_of_one_IPv6_network_share_one_limit(
        string first,
        string second,
        int expected)
    {
        await using var app = await StartAsync((PerUser, 1));

        Assert.Equal(200, await CallFromAsync(app, first));
        Assert.Equal(expected, await CallFromAsync(app, second));
    }

    [Fact]
    public async Task An_application_at_the_limit_of_its_user_blocks_neither_another_one_nor_the_browser()
    {
        await using var app = await StartAsync((PerUser, 1));
        using var claude = Client(app, "ada", "claude");
        using var codex = Client(app, "ada", "codex");
        using var browser = app.Client("ada", TestTenants.Acme);

        Assert.Equal([200, 429], await CallAsync(claude, Me, times: 2));

        Assert.Equal([200], await CallAsync(codex, Me));
        Assert.Equal([200], await CallAsync(browser, Me));
    }

    [Fact]
    public async Task An_application_has_one_limit_for_all_its_users_in_a_tenant()
    {
        await using var app = await StartAsync((PerApplication, 2));

        Assert.Equal([200], await CallAsync(Client(app, "ada", "claude"), Me));
        Assert.Equal([200], await CallAsync(Client(app, "bea", "claude"), Me));
        Assert.Equal([429], await CallAsync(Client(app, "cleo", "claude"), Me));

        Assert.Equal([200], await CallAsync(Client(app, "cleo", "codex"), Me));
        Assert.Equal([200, 200, 200], await CallAsync(app.Client("ada", TestTenants.Acme), Me, times: 3));
        Assert.Equal([200], await CallAsync(Client(app, "dora", "claude", TestTenants.Globex), Me));
    }

    [Fact]
    public async Task A_tenant_can_lower_the_limits_for_itself_but_not_raise_them()
    {
        var admin = new AdminChoices { [TestTenants.Acme] = "1", [TestTenants.Globex] = "100" };
        await using var app = await StartAsync(
            builder => builder.Services.AddSingleton<ISettingValueSource>(admin),
            limits: null,
            (PerUser, 2));

        Assert.Equal([200, 429], await CallAsync(app.Client("ada", TestTenants.Acme), Me, times: 2));
        Assert.Equal([200, 200, 429], await CallAsync(app.Client("ada", TestTenants.Globex), Me, times: 3));
    }

    [Fact]
    public async Task The_strict_policy_limits_an_endpoint_harder()
    {
        await using var app = await StartAsync((nameof(RateLimitSettings.StrictRequests), 1));
        using var client = app.Client();

        Assert.Equal([200, 429], await CallAsync(client, "/strict", times: 2));
        Assert.Equal([200], await CallAsync(client, Anonymous));
    }

    [Fact]
    public async Task Health_probes_and_requests_without_an_endpoint_do_not_count()
    {
        await using var app = await StartAsync((PerUser, 1));
        using var client = app.Client();

        Assert.Equal([200, 200, 200], await CallAsync(client, ModeratoHealth.LivePath, times: 3));
        Assert.Equal([404, 404, 404], await CallAsync(client, "/assets/chunk.js", times: 3));
        Assert.Equal([200], await CallAsync(client, Anonymous));
    }

    [Fact]
    public async Task An_own_counter_is_shared_by_the_servers_that_use_it()
    {
        var shared = new ConcurrentDictionary<RateLimitCount, RateLimiter>();
        void CountTogether(RateLimitsBuilder limits) => limits.CountWith((_, count) => shared.GetOrAdd(
            count,
            key => new ConcurrencyLimiter(new ConcurrencyLimiterOptions { PermitLimit = key.PermitLimit })));
        await using var first = await StartAsync(_ => { }, CountTogether, (PerUser, 5));
        await using var second = await StartAsync(_ => { }, CountTogether, (PerUser, 5));

        await CallAsync(first.Client("ada", TestTenants.Acme), Me);
        await CallAsync(second.Client("ada", TestTenants.Acme), Me);

        var (count, limiter) = Assert.Single(shared);
        Assert.Equal((5, TimeSpan.FromMinutes(1)), (count.PermitLimit, count.Window));
        Assert.Equal($"user/{TestTenants.Acme}//ada", count.Key);
        Assert.Equal(2, limiter.GetStatistics()!.TotalSuccessfulLeases);
    }

    [Fact]
    public async Task A_host_behind_a_gateway_that_limits_has_no_limits_of_its_own()
    {
        await using var app = await StartAsync(_ => { }, limits => limits.LeaveToGateway());

        Assert.Equal(
            Enumerable.Repeat(200, 12),
            await CallAsync(app.Client(), "/strict", times: 12));
    }

    private static Task<WebApplication> StartAsync(params (string Name, int Value)[] settings) =>
        StartAsync(_ => { }, limits: null, settings);

    private static async Task<WebApplication> StartAsync(
        Action<WebApplicationBuilder> arrange,
        Action<RateLimitsBuilder>? limits,
        params (string Name, int Value)[] settings) => await TestHost.StartAsync(
            builder =>
            {
                builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
                builder.Services.AddModeratoTestAuthentication();
                builder.Services.AddHttpContextAccessor();
                builder.Services.AddTransient<IClaimsTransformation, ClientOfTheHeader>();
                arrange(builder);
            },
            app => app.MapGet("/strict", () => TypedResults.Ok())
                .AllowAnonymous()
                .RequireRateLimiting(ModeratoPolicies.StrictRateLimit),
            new Dictionary<string, string?>(settings.Select(
                setting => KeyValuePair.Create(
                    $"{RateLimitSettings.Section}:{setting.Name}",
                    (string?)$"{setting.Value}")))
            {
                ["Moderato:MultiTenancy:Tenants:1:Id"] = TestTenants.Globex,
                ["Moderato:MultiTenancy:Tenants:1:Slug"] = "globex",
                ["Moderato:MultiTenancy:Tenants:1:Name"] = "Globex",
            },
            limits);

    private static HttpClient Client(
        WebApplication app,
        string user,
        string application,
        string tenant = TestTenants.Acme)
    {
        var client = app.Client(user, tenant);
        client.DefaultRequestHeaders.Add(ClientHeader, application);
        return client;
    }

    private static async Task<int> CallFromAsync(WebApplication app, string address)
    {
        var context = await app.GetTestServer().SendAsync(
            request =>
            {
                request.Request.Path = Anonymous;
                request.Connection.RemoteIpAddress = IPAddress.Parse(address);
            },
            TestContext.Current.CancellationToken);
        return context.Response.StatusCode;
    }

    private static async Task<List<int>> CallAsync(HttpClient client, string path, int times = 1)
    {
        var statuses = new List<int>();
        for (var call = 0; call < times; call++)
        {
            using var response = await client.GetAsync(
                new Uri(path, UriKind.Relative),
                TestContext.Current.CancellationToken);
            statuses.Add((int)response.StatusCode);
        }

        return statuses;
    }

#pragma warning disable CA1812 // Created by dependency injection.
    private sealed class ClientOfTheHeader(
        IHttpContextAccessor http
    ) : IClaimsTransformation
#pragma warning restore CA1812
    {
        public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
        {
            var client = http.HttpContext!.Request.Headers[ClientHeader].ToString();
            if (client.Length > 0 && !principal.HasClaim(claim => claim.Type == "client_id"))
                principal.AddIdentity(new ClaimsIdentity([new Claim("client_id", client)]));
            return Task.FromResult(principal);
        }
    }

    // The requests per user that each tenant chose.
    private sealed class AdminChoices : Dictionary<string, string>, ISettingValueSource
    {
        public string? Find(SettingLayer layer, string scope, string key) =>
            layer == SettingLayer.Tenant && key == $"{RateLimitSettings.Section}:{PerUser}"
                ? this.GetValueOrDefault(scope)
                : null;

        public StoredSettingLimit? FindLimit(SettingLayer layer, string scope, string key) => null;

        public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);
    }
}
