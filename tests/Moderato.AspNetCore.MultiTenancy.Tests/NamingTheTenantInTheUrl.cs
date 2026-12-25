using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.MultiTenancy.Tests;

/// <summary>The app chooses how a request names its tenant (ADR-0064): the path in its own format, the subdomain, or a
/// resolver of its own, alone or together.</summary>
public sealed class NamingTheTenantInTheUrl
{
    [Theory]
    [InlineData("/t/{tenant}", "/t/acme")]
    [InlineData("/org/{tenant}", "/org/acme")]
    [InlineData("/{tenant}", "/acme")]
    [InlineData("/x/{tenant}/app", "/x/acme/app")]
    public async Task The_path_has_the_format_of_the_app_and_links_keep_it(string format, string at)
    {
        await using var app = await StartAsync(tenants => tenants.UsePath(format));
        using var client = app.CreateClient();

        Assert.Equal(TestTenants.Acme, await TextAsync(client, $"{at}/tenant"));
        Assert.Equal($"{at}/tenant", await TextAsync(client, $"{at}/link"));
    }

    [Theory]
    [InlineData("/org/{tenant}", "/orders?page=2", "/org/globex/orders?page=2")]
    [InlineData("/org/{tenant}", "/org/acme/orders", "/org/acme/orders")]
    [InlineData("/{tenant}", "/orders", "/globex/orders")]
    [InlineData("/{tenant}", "/orders?page=2", "/globex/orders?page=2")]
    [InlineData("/{tenant}", "/globex/orders", "/globex/orders")]
    public async Task A_link_from_outside_a_request_has_the_path_of_its_tenant(
        string format,
        string path,
        string expected)
    {
        await using var app = await StartAsync(tenants => tenants.UsePath(format));
        using var client = app.CreateClient(userId: null, tenantId: null);

        Assert.Equal(expected, await TextAsync(client, $"/api/mail-link?url={path}"));
    }

    [Theory]
    [InlineData("/orders", "/globex/orders")]
    [InlineData("/globex/orders", "/globex/orders")]
    [InlineData("/acme/orders", "/acme/orders")]
    [InlineData("/acme-old/orders", "/acme-old/orders")]
    public async Task A_return_url_without_a_prefix_keeps_only_a_tenant_the_app_knows(string path, string expected)
    {
        await using var app = await StartAsync(tenants => tenants.UsePath("/{tenant}"));
        using var client = app.CreateClient(userId: null, tenantId: null);

        Assert.Equal(expected, await TextAsync(client, $"/api/return-link?url={path}"));
    }

    [Theory]
    [InlineData("t/{tenant}")]
    [InlineData("/t")]
    [InlineData("/t/{tenant}/")]
    [InlineData("/t-{tenant}")]
    [InlineData("/{tenant}/{tenant}")]
    public void A_path_without_the_tenant_as_one_whole_segment_is_refused(string format) =>
        Assert.Throws<ArgumentException>(
            () => new ServiceCollection().AddModeratoTenantResolution(tenants => tenants.UsePath(format)));

    [Theory]
    [InlineData("/api/tenant")]
    [InlineData("/account")]
    [InlineData("/account/assets/account.js")]
    [InlineData("/sign-in-refused")]
    public async Task Without_a_prefix_the_paths_of_the_app_itself_are_no_tenant(string path)
    {
        await using var app = await StartAsync(tenants => tenants.UsePath("/{tenant}"));
        using var client = app.CreateClient(userId: null, tenantId: null);

        Assert.Equal("host", await TextAsync(client, path));
    }

    [Theory]
    [InlineData("http://acme.app.test/tenant", TestTenants.Acme)]
    [InlineData("http://acme.localhost:5000/tenant", TestTenants.Acme)]
    [InlineData("http://acme.dev.localhost:5000/tenant", TestTenants.Acme)]
    [InlineData("http://app.test/tenant", "host")]
    [InlineData("http://www.app.test/tenant", "host")]
    [InlineData("http://10.0.0.4/tenant", "host")]
    public async Task The_subdomain_names_the_tenant_locally_too(string address, string expected)
    {
        await using var app = await StartAsync(
            tenants => tenants.UseSubdomain("localhost", "dev.localhost", "app.test"));
        using var client = app.CreateClient(userId: null, tenantId: null);

        Assert.Equal(expected, await TextAsync(client, address));
    }

    [Theory]
    [InlineData("http://localhost/t/acme-old/tenant?page=2", "/t/acme/tenant?page=2")]
    [InlineData("http://acme-old.app.test:8080/tenant?page=2", "http://acme.app.test:8080/tenant?page=2")]
    [InlineData("http://localhost/t/acme-old", "/t/acme")]
    public async Task A_former_slug_redirects_to_the_same_page_of_the_renamed_tenant(string address, string expected)
    {
        await using var app = await StartAsync(tenants => tenants.UsePath("/t/{tenant}").UseSubdomain("app.test"));
        using var client = app.CreateClient(userId: null, tenantId: null);

        using var response = await GetAsync(client, address);

        await response.AssertStatusAsync(HttpStatusCode.TemporaryRedirect);
        Assert.Equal(expected, response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("/t/nowhere/tenant")]
    [InlineData("/t/nowhere/page-of-the-web-app")]
    [InlineData("/t/Not_A_Slug/tenant")]
    [InlineData("/t/globex/tenant")]
    public async Task A_tenant_the_user_does_not_belong_to_is_as_unknown_as_one_that_does_not_exist(string address)
    {
        await using var app = await StartAsync(tenants => tenants.UsePath("/t/{tenant}"));
        using var client = app.CreateClient(tenantId: TestTenants.Acme);

        using var response = await GetAsync(client, address);

        await response.AssertProblemAsync(HttpStatusCode.NotFound, TenancyProblemCodes.TenantUnknown);
    }

    [Theory]
    [InlineData(TestTenants.Acme, HttpStatusCode.OK)]
    [InlineData(TestTenants.Globex, HttpStatusCode.BadRequest)]
    public async Task Two_resolvers_that_disagree_are_refused(string header, HttpStatusCode expected)
    {
        await using var app = await StartAsync(tenants => tenants.UsePath("/t/{tenant}").UseHeader());
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(ContextHeaders.TenantId, header);

        using var response = await GetAsync(client, "/t/acme/tenant");

        if (expected == HttpStatusCode.OK)
            await response.AssertStatusAsync(expected);
        else
            await response.AssertProblemAsync(expected, TenancyProblemCodes.TenantConflict);
    }

    [Theory]
    [InlineData("path", "https://app.test/t/globex/orders?page=2")]
    [InlineData("subdomain", "https://globex.app.test/orders?page=2")]
    [InlineData("claim", "https://app.test/orders?page=2")]
    public async Task A_link_in_a_mail_carries_the_address_of_the_tenant(string choice, string expected)
    {
        await using var app = await StartAsync(tenants => _ = choice switch
        {
            "path" => tenants.UsePath("/t/{tenant}"),
            "subdomain" => tenants.UseSubdomain("app.test"),
            _ => tenants.UseClaim(),
        });
        using var client = app.CreateClient(tenantId: TestTenants.Globex);
        var address = choice switch
        {
            "path" => "/t/globex/api/mail-uri",
            "subdomain" => "http://globex.app.test/api/mail-uri",
            _ => "/api/mail-uri",
        };

        Assert.Equal(expected, await TextAsync(client, address));
    }

    [Fact]
    public async Task An_app_that_does_not_choose_a_resolver_does_not_start()
    {
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync(_ => { }));

        Assert.Contains("UsePath", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_app_adds_a_resolver_of_its_own()
    {
        await using var app = await StartAsync(tenants => tenants.UseResolver<QueryTenantResolver>());
        using var client = app.CreateClient(tenantId: TestTenants.Globex);

        Assert.Equal(TestTenants.Globex, await TextAsync(client, "/tenant?organisation=globex"));
    }

    private static Task<TestApp> StartAsync(Action<TenantResolutionBuilder> tenants) =>
        TestApp.StartAsync(Map, tenants: tenants);

    private static void Map(WebApplication app)
    {
        app.MapGet("/tenant", TenantOf).WithName("tenant");
        app.MapGet("/api/tenant", TenantOf);
        app.MapGet("/account/{**asset}", TenantOf);
        app.MapGet("/sign-in-refused", TenantOf);
        app.MapGet("/link", (HttpContext context, LinkGenerator links) => links.GetPathByName(context, "tenant"));
        app.MapGet(
            "/api/mail-link",
            (string url, TenantLinks links) => links.PathOf(TenantSlug.From("globex"), url));
        app.MapGet(
            "/api/mail-uri",
            async (ITenantLinks links, CancellationToken ct) => (await links.UriOfAsync(
                TenantId.Parse(TestTenants.Globex, null),
                new Uri("https://app.test"),
                "/orders?page=2",
                ct)).AbsoluteUri);
        app.MapGet(
            "/api/return-link",
            async (string url, TenantLinks links, CancellationToken ct) =>
                await links.PathOfAsync(TenantId.Parse(TestTenants.Globex, null), url, ct));
    }

    private static string TenantOf(ITenantContext tenant) => tenant.TenantId?.ToString() ?? "host";

    private static async Task<string> TextAsync(HttpClient client, string url)
    {
        using var response = await GetAsync(client, url);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string url) =>
        client.GetAsync(new Uri(url, UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);

#pragma warning disable CA1812 // Created by dependency injection.
    private sealed class QueryTenantResolver : ITenantResolver
#pragma warning restore CA1812
    {
        public ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult(
                context.Request.Query["organisation"].FirstOrDefault() is { } slug
                    ? TenantReference.BySlug(slug)
                    : null);
    }
}
