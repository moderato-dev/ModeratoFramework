using System.Net;
using Moderato.Contracts;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Tests.Fixtures;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Tenants.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ListingTenants(
    TenantsDatabase database
) : IClassFixture<TenantsDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_list_is_searched_by_name_and_slug_and_comes_in_pages()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var first = await app.CreateTenantAsync("listed-a");
        await app.RenamedAsync(await app.CreateTenantAsync("listed-b"), "other-slug");
        await app.CreateTenantAsync("listed-c");

        var page = await SearchAsync(app, new { search = "listed", pageSize = 1 });
        var bySlug = await SearchAsync(app, new { search = "OTHER-SL" });

        Assert.Equal((2, 2), (page.TotalItems, page.TotalPages));
        Assert.Equal((first.TenantId, "Name of listed-a"), (page.Items[0].TenantId, page.Items[0].Name));
        Assert.Equal(["Renamed"], bySlug.Items.Select(tenant => tenant.Name));
    }

    [Fact]
    public async Task A_suspended_tenant_stays_in_the_list_and_says_so()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var active = await app.CreateTenantAsync("status-a");
        var suspended = await app.CreateTenantAsync("status-b");
        using var suspend = await app.PostAsync($"/{suspended.TenantId}/suspend");

        var all = await SearchAsync(app, new { search = "status-" });
        var onlySuspended = await SearchAsync(app, new { search = "status-", isSuspended = true });
        var onlyActive = await SearchAsync(app, new { search = "status-", isSuspended = false });

        Assert.Equal([false, true], all.Items.Select(tenant => tenant.IsSuspended));
        Assert.Equal(suspended.TenantId, Assert.Single(onlySuspended.Items).TenantId);
        Assert.Equal(active.TenantId, Assert.Single(onlyActive.Items).TenantId);
    }

    [Fact]
    public async Task Only_a_platform_user_with_the_permission_sees_it()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var member = app.CreateClient(tenant.TenantId);
        using var other = app.CreateClient(tenantId: null, TenantsPermissions.Create);

        using var fromTenant = await SendAsync(member, new { });
        using var withoutPermission = await SendAsync(other, new { });

        await fromTenant.AssertProblemAsync(HttpStatusCode.Forbidden, "tenancy.platform-user-required");
        await withoutPermission.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_app_that_keeps_no_users_per_tenant_says_so()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var client = app.CreateClient();

        using var users = await SendAsync(client, new { }, $"/{tenant.TenantId}/users");
        using var unknown = await SendAsync(client, new { }, $"/{TenantId.New(app.Time)}/users");

        await users.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "tenants.users-not-supported");
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "tenants.not-found");
    }

    private static async Task<PagedResult<TenantListItem>> SearchAsync(TenantsApp app, object query)
    {
        using var client = app.CreateClient();
        using var response = await SendAsync(client, query);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResult<TenantListItem>>(Token))!;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, object query, string path = "")
    {
        using var request = new HttpRequestMessage(new HttpMethod("QUERY"), TenantsApp.Url(path))
        {
            Content = JsonContent.Create(query),
        };
        return await client.SendAsync(request, Token);
    }
}
