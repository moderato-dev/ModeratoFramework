using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.MultiTenancy.Tests;

/// <summary>
/// Each request runs in its tenant (default: claim <c>tenant_id</c>), checked against the catalog. Anonymous requests
/// stay in host scope for authorization to answer; opted-out endpoints (webhooks) select the tenant of their payload
/// themselves.
/// </summary>
public sealed class ResolvingTheTenant
{
    [Fact]
    public async Task Puts_the_request_in_the_tenant_of_its_tenant_id_claim()
    {
        await using var app = await TestApp.StartAsync(MapTenantEcho);
        using var client = app.CreateClient(tenantId: TestTenants.Globex);

        using var response = await GetAsync(client, "/tenant");

        Assert.Equal(
            TestTenants.Globex,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Leaves_an_anonymous_request_in_host_scope_for_authorization_to_answer()
    {
        await using var app = await TestApp.StartAsync(MapTenantEcho);
        using var client = app.CreateClient(userId: null, tenantId: null);

        using var open = await GetAsync(client, "/tenant");
        using var protectedResponse = await GetAsync(client, "/protected");

        Assert.Equal("host", await open.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        await protectedResponse.AssertStatusAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Answers_403_for_a_signed_in_user_without_a_tenant()
    {
        await using var app = await TestApp.StartAsync(MapTenantEcho);
        using var client = app.CreateClient(tenantId: null);

        using var response = await GetAsync(client, "/tenant");

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, TenancyProblemCodes.TenantRequired);
    }

    [Theory]
    [InlineData(TestTenants.Initech)]
    [InlineData("acme")]
    public async Task Answers_403_for_a_tenant_the_catalog_does_not_know(string tenantId)
    {
        await using var app = await TestApp.StartAsync(MapTenantEcho);
        using var client = app.CreateClient(tenantId: tenantId);

        using var response = await GetAsync(client, "/tenant");

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, TenancyProblemCodes.TenantUnknown);
    }

    [Fact]
    public async Task Answers_404_for_an_unknown_tenant_when_the_strategy_lets_clients_choose_it()
    {
        await using var app = await TestApp.StartAsync(
            MapTenantEcho,
            services => services.Configure<TenantResolutionOptions>(
                options => options.UnknownTenantStatusCode = StatusCodes.Status404NotFound));
        using var client = app.CreateClient(tenantId: TestTenants.Initech);

        using var response = await GetAsync(client, "/tenant");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, TenancyProblemCodes.TenantUnknown);
    }

    [Fact]
    public async Task Reads_the_configured_claim_type()
    {
        await using var app = await TestApp.StartAsync(MapTenantEcho,
            services => services.Configure<TenantResolutionOptions>(options => options.ClaimType = "tid"),
            authentication => authentication.TenantIdClaimType = "tid");
        using var client = app.CreateClient(tenantId: TestTenants.Globex);

        using var response = await GetAsync(client, "/tenant");

        Assert.Equal(
            TestTenants.Globex,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Uses_the_resolver_of_the_project_strategy()
    {
        await using var app = await TestApp.StartAsync(
            MapTenantEcho,
            services => services.AddModeratoTenantResolution<HeaderTenantResolver>());
        using var client = app.CreateClient(tenantId: null);
        client.DefaultRequestHeaders.Add("X-Tenant", TestTenants.Globex);

        using var response = await GetAsync(client, "/tenant");

        Assert.Equal(
            TestTenants.Globex,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Skips_endpoints_that_opt_out()
    {
        await using var app = await TestApp.StartAsync(
            app => app.MapGet("/webhooks/ping", TenantOf).SkipTenantResolution());
        using var client = app.CreateClient(tenantId: TestTenants.Initech);

        using var response = await GetAsync(client, "/webhooks/ping");

        Assert.Equal("host", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(TestTenants.Globex, TestTenants.Globex)]
    [InlineData(TestTenants.Initech, "404")]
    [InlineData("globex", "404")]
    [InlineData(null, "404")]
    public async Task Lets_an_opted_out_endpoint_select_the_tenant_of_its_payload(
        string? payloadTenant,
        string expected)
    {
        await using var app = await TestApp.StartAsync(
            app => app.MapPost("/webhooks/payments", PaymentWebhookAsync).AllowAnonymous().SkipTenantResolution());
        using var client = app.CreateClient(userId: null, tenantId: null);

        using var response = await client.PostAsJsonAsync(
            new Uri("/webhooks/payments", UriKind.Relative),
            new PaymentNotification(payloadTenant),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode == HttpStatusCode.NotFound
            ? "404"
            : await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    // A webhook: anonymous, no tenant from the request; the payload names it, checked against the catalog.
    private static async Task<IResult> PaymentWebhookAsync(
        PaymentNotification notification,
        TenantSelection tenant,
        ITenantContext context,
        CancellationToken cancellationToken)
    {
        if (!await tenant.TrySelectAsync(notification.TenantId, cancellationToken))
            return TypedResults.NotFound();

        return TypedResults.Text(context.RequiredTenantId.ToString());
    }

    private static void MapTenantEcho(WebApplication app)
    {
        app.MapGet("/tenant", TenantOf);
        app.MapGet("/protected", TenantOf).RequireAuthorization();
    }

    private static string TenantOf(ITenantContext tenant) => tenant.TenantId?.ToString() ?? "host";

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string uri) =>
        await client.GetAsync(new Uri(uri, UriKind.Relative), TestContext.Current.CancellationToken);

    private sealed record PaymentNotification(string? TenantId);

    [Fact]
    public async Task Refuses_every_request_of_a_suspended_tenant_also_to_read()
    {
        await using var app = await TestApp.StartAsync(MapTenantEcho);
        using var client = app.CreateClient(tenantId: TestApp.Suspended);

        using var response = await GetAsync(client, "/tenant");

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, TenancyProblemCodes.TenantSuspended);
    }

    [Fact]
    public async Task Selects_no_suspended_tenant_for_a_webhook()
    {
        await using var app = await TestApp.StartAsync(web => web
            .MapPost("/webhook", async (TenantSelection tenants, CancellationToken cancellationToken) =>
                TypedResults.Ok(await tenants.TrySelectAsync(TestApp.Suspended, cancellationToken)))
            .SkipTenantResolution());
        using var client = app.CreateClient(userId: null, tenantId: null);

        using var response = await client.PostAsync(
            new Uri("/webhook", UriKind.Relative),
            content: null,
            TestContext.Current.CancellationToken);

        Assert.Equal("false", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
