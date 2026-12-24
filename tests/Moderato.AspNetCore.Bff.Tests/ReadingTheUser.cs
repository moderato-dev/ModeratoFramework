using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.MultiTenancy;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary><c>GET /bff/user</c>, as <c>@moderato-dev/shell</c> (<c>auth.ts</c>) reads it.</summary>
public sealed class ReadingTheUser
{
    [Fact]
    public async Task Without_a_session_the_user_is_401()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.FetchAsync("/bff/user");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_user_has_exactly_the_shape_the_shell_expects()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(
            new FakeOidcUser("u-1", "Jan Janssens")
            {
                Email = "jan@example.test",
                Tenant = "acme",
                TenantId = Guid.Parse(TestTenants.Acme),
                Roles = ["teller"]
            });

        using var response = await browser.FetchAsync("/bff/user");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var user = json.RootElement;
        Assert.Equal(
            ["sub", "name", "email", "tenantId", "tenantSlug", "permissions", "logoutUrl"],
            user.EnumerateObject().Select(property => property.Name));
        Assert.Equal("u-1", user.GetProperty("sub").GetString());
        Assert.Equal("Jan Janssens", user.GetProperty("name").GetString());
        Assert.Equal("jan@example.test", user.GetProperty("email").GetString());
        Assert.Equal(TestTenants.Acme, user.GetProperty("tenantId").GetString());
        Assert.Equal("acme", user.GetProperty("tenantSlug").GetString());
        Assert.Equal(
            [BffApp.OpenAccounts, BffApp.ReadAccounts],
            user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
        Assert.StartsWith("/bff/logout?sid=", user.GetProperty("logoutUrl").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Email_and_tenant_are_left_out_when_the_identity_provider_has_none()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("u-2", "No Tenant"));

        using var response = await browser.FetchAsync("/bff/user");

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            ["sub", "name", "permissions", "logoutUrl", "isTenantMissing"],
            json.RootElement.EnumerateObject().Select(property => property.Name));
        Assert.Empty(json.RootElement.GetProperty("permissions").EnumerateArray());
    }

    [Fact]
    public async Task A_user_without_the_tenant_claim_misses_a_tenant()
    {
        await using var app = await BffApp.StartAsync();

        Assert.True(await IsTenantMissingAsync(app));
    }

    [Fact]
    public async Task With_a_tenant_strategy_of_the_app_the_user_says_nothing_about_a_missing_tenant()
    {
        await using var app = await BffApp.StartAsync(arrange: builder =>
            builder.Services.AddModeratoTenantResolution<HeaderTenantResolver>());

        Assert.False(await IsTenantMissingAsync(app));
    }

    private static async Task<bool> IsTenantMissingAsync(BffApp app)
    {
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("u-2", "No Tenant"));
        using var response = await browser.FetchAsync("/bff/user");
        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.TryGetProperty("isTenantMissing", out var isMissing) && isMissing.GetBoolean();
    }

    [Fact]
    public async Task With_a_session_a_request_without_the_csrf_header_is_rejected()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("u-1", "Jan Janssens")
        {
            Tenant = "acme",
            TenantId = Guid.Parse(TestTenants.Acme),
        });

        using var response = await browser.FetchAsync("/bff/user", hasCsrfHeader: false);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.CsrfHeaderRequired);
    }

#pragma warning disable CA1812 // Created by dependency injection.
    private sealed class HeaderTenantResolver : ITenantResolver
#pragma warning restore CA1812
    {
        public ValueTask<string?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult<string?>(context.Request.Headers["Tenant"]);
    }
}
