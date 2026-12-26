using System.Net;
using Moderato.Modules.Tenants.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Tenants.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RenamingATenant(
    TenantsDatabase database
) : IClassFixture<TenantsDatabase>
{
    [Fact]
    public async Task The_id_stays_and_a_reserved_old_slug_keeps_redirecting()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var (old, current) = (TenantsApp.NewSlug("old"), TenantsApp.NewSlug("new"));
        var tenant = await app.CreateTenantAsync(old);

        var renamed = await app.RenamedAsync(tenant, current);
        app.Time.Advance(TimeSpan.FromDays(3650));
        var found = await app.FindBySlugAsync(old);

        Assert.Equal((tenant.TenantId, current, "Renamed"), (renamed.TenantId, renamed.Slug.Value, renamed.Name));
        Assert.Equal((old, null), (Assert.Single(renamed.FormerSlugs).Slug.Value, renamed.FormerSlugs[0].FreeFrom));
        Assert.Equal((tenant.TenantId, current), (found!.Id, found.Slug.Value));
    }

    [Fact]
    public async Task An_old_slug_that_is_free_after_a_period_redirects_until_then_and_can_then_be_taken()
    {
        await using var app = await TenantsApp.StartAsync(
            database.ConnectionString,
            tenants => tenants.FreeOldSlugsAfter(TimeSpan.FromDays(30)));
        var old = TenantsApp.NewSlug("old");
        var tenant = await app.CreateTenantAsync(old);
        await app.RenamedAsync(tenant, TenantsApp.NewSlug("new"));

        app.Time.Advance(TimeSpan.FromDays(29));
        Assert.Equal(tenant.TenantId, (await app.FindBySlugAsync(old))!.Id);

        app.Time.Advance(TimeSpan.FromDays(1));
        Assert.Null(await app.FindBySlugAsync(old));
        var other = await app.CreateTenantAsync(old);
        Assert.Equal(other.TenantId, (await app.FindBySlugAsync(old))!.Id);
    }

    [Fact]
    public async Task An_open_old_slug_is_free_at_once()
    {
        await using var app = await TenantsApp.StartAsync(
            database.ConnectionString,
            tenants => tenants.FreeOldSlugsAtOnce());
        var old = TenantsApp.NewSlug("old");
        var renamed = await app.RenamedAsync(await app.CreateTenantAsync(old), TenantsApp.NewSlug("new"));

        Assert.Empty(renamed.FormerSlugs);
        Assert.Null(await app.FindBySlugAsync(old));
        await app.CreateTenantAsync(old);
    }

    [Fact]
    public async Task A_tenant_can_go_back_to_its_own_old_slug()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var (old, current) = (TenantsApp.NewSlug("old"), TenantsApp.NewSlug("new"));

        var renamed = await app.RenamedAsync(await app.CreateTenantAsync(old), current);
        var back = await app.RenamedAsync(renamed, old);

        Assert.Equal((old, current), (back.Slug.Value, Assert.Single(back.FormerSlugs).Slug.Value));
    }

    [Fact]
    public async Task The_slug_of_another_tenant_also_a_reserved_old_one_is_refused()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var (old, current) = (TenantsApp.NewSlug("old"), TenantsApp.NewSlug("new"));
        await app.RenamedAsync(await app.CreateTenantAsync(old), current);
        var other = await app.CreateTenantAsync(TenantsApp.NewSlug());

        using var reserved = await app.RenameAsync(other, old);
        using var used = await app.RenameAsync(other, current);

        var problem = await reserved.AssertProblemAsync(HttpStatusCode.Conflict, "tenants.slug-taken");
        Assert.Contains("\"field\":\"Slug\"", problem.Extensions["fieldErrors"]?.ToString(), StringComparison.Ordinal);
        await used.AssertProblemAsync(HttpStatusCode.Conflict, "tenants.slug-taken");
    }

    [Fact]
    public async Task A_change_on_an_old_version_is_refused()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        await app.RenamedAsync(tenant, tenant.Slug.Value);

        using var stale = await app.RenameAsync(tenant, tenant.Slug.Value);

        await stale.AssertStatusAsync(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task A_released_slug_no_longer_redirects_and_can_be_claimed()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var old = TenantsApp.NewSlug("old");
        await app.RenamedAsync(await app.CreateTenantAsync(old), TenantsApp.NewSlug("new"));

        using var released = await app.ReleaseAsync(old);

        await released.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Null(await app.FindBySlugAsync(old));
        await app.CreateTenantAsync(old);
    }

    [Fact]
    public async Task A_slug_in_use_or_an_unknown_one_cannot_be_released()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var slug = TenantsApp.NewSlug();
        await app.CreateTenantAsync(slug);

        using var used = await app.ReleaseAsync(slug);
        using var unknown = await app.ReleaseAsync(TenantsApp.NewSlug());

        await used.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "tenants.slug-in-use");
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "tenants.slug-not-found");
    }
}
