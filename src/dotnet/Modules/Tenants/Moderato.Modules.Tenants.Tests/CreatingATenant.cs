using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Tests.Fixtures;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Tenants.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class CreatingATenant(
    TenantsDatabase database
) : IClassFixture<TenantsDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_tenant_is_in_use_at_once()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var slug = TenantsApp.NewSlug();

        var tenant = await app.CreateTenantAsync(slug);
        using var work = await app.WorkInAsync(tenant.TenantId);

        Assert.Equal((slug, false, 1), (tenant.Slug.Value, tenant.IsSuspended, tenant.Version));
        Assert.Equal(tenant.TenantId, (await app.FindBySlugAsync(slug))!.Id);
        await work.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_slug_in_use_is_refused()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var slug = TenantsApp.NewSlug();
        await app.CreateTenantAsync(slug);
        using var client = app.CreateClient();

        using var response = await client.PostAsJsonAsync(TenantsApp.Url(""), new { slug, name = "Other" }, Token);

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "tenants.slug-taken");
        Assert.Contains("\"field\":\"Slug\"", problem.Extensions["fieldErrors"]?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Of_two_requests_for_one_slug_at_the_same_moment_one_wins()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var slug = TenantsApp.NewSlug();
        using var client = app.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(
            _ => client.PostAsJsonAsync(TenantsApp.Url(""), new { slug, name = "Racer" }, Token)));

        Assert.Equal(
            [HttpStatusCode.Created, .. Enumerable.Repeat(HttpStatusCode.Conflict, 4)],
            responses.Select(response => response.StatusCode).Order());
        Array.ForEach(responses, response => response.Dispose());
    }

    [Fact]
    public async Task A_first_admin_is_refused_in_an_app_without_tenant_admins_and_no_tenant_is_left()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var slug = TenantsApp.NewSlug();
        using var client = app.CreateClient();

        using var response = await client.PostAsJsonAsync(
            TenantsApp.Url(""),
            new { slug, name = "Acme", firstAdminEmail = "ada@acme.test" },
            Token);

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "tenants.first-admin-not-supported");
        Assert.Null(await app.FindBySlugAsync(slug));
    }

    [Theory]
    [InlineData("Not A Slug", "Acme")]
    [InlineData("valid-slug", "   ")]
    public async Task An_invalid_slug_or_name_is_refused(string slug, string name)
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();

        using var response = await client.PostAsJsonAsync(TenantsApp.Url(""), new { slug, name }, Token);

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Without_the_permission_or_from_inside_a_tenant_it_is_refused()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        var body = new { slug = TenantsApp.NewSlug(), name = "Refused" };
        using var reader = app.CreateClient(permissions: TenantsPermissions.Read);
        using var tenantAdmin = app.CreateClient(tenant.TenantId);

        using var withoutPermission = await reader.PostAsJsonAsync(TenantsApp.Url(""), body, Token);
        using var fromTenant = await tenantAdmin.PostAsJsonAsync(TenantsApp.Url(""), body, Token);

        await withoutPermission.AssertStatusAsync(HttpStatusCode.Forbidden);
        await fromTenant.AssertProblemAsync(HttpStatusCode.Forbidden, "tenancy.platform-user-required");
        Assert.Null(await app.FindBySlugAsync(body.slug));
    }

    [Fact]
    public async Task The_apps_own_code_creates_one_with_the_same_use_case_and_its_own_id()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var id = TenantId.New(app.Time);
        await using var scope = app.Services.CreateAsyncScope();
        var tenantCreator = scope.ServiceProvider.GetRequiredService<ITenantCreator>();

        var created = await tenantCreator.CreateAsync(
            new NewTenant(TenantSlug.From(TenantsApp.NewSlug()), "Signed up") { Id = id },
            Token);
        var again = await tenantCreator.CreateAsync(
            new NewTenant(TenantSlug.From(TenantsApp.NewSlug()), "Signed up") { Id = id },
            Token);

        Assert.Equal((id, "Signed up"), (created.Value.TenantId, created.Value.Name));
        Assert.True(again.Error is TenantExistsError);
    }

    [Fact]
    public async Task A_job_or_message_cannot_create_one()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var slug = TenantSlug.From(TenantsApp.NewSlug());
        await using var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().RunAsSystem(SystemActors.Job("sign-up"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<ITenantCreator>().CreateAsync(
                new NewTenant(slug, "Refused"),
                Token));

        Assert.Null(await app.FindBySlugAsync(slug.ToString()));
    }
}
