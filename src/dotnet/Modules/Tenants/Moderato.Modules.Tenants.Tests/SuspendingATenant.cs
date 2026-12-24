using System.Net;
using Moderato.Modules.Tenants.Tests.Fixtures;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Tenants.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SuspendingATenant(
    TenantsDatabase database
) : IClassFixture<TenantsDatabase>
{
    [Fact]
    public async Task Nobody_gets_in_until_the_suspension_is_lifted()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var before = await app.WorkInAsync(tenant.TenantId);

        using var suspend = await app.PostAsync($"/{tenant.TenantId}/suspend");
        using var during = await app.WorkInAsync(tenant.TenantId);
        using var resume = await app.PostAsync($"/{tenant.TenantId}/resume");
        using var after = await app.WorkInAsync(tenant.TenantId);

        await before.AssertStatusAsync(HttpStatusCode.OK);
        await suspend.AssertStatusAsync(HttpStatusCode.OK);
        await during.AssertProblemAsync(HttpStatusCode.Forbidden, "tenancy.tenant-suspended");
        await resume.AssertStatusAsync(HttpStatusCode.OK);
        await after.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Another_instance_knows_within_a_second()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        await using var other = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var before = await other.WorkInAsync(tenant.TenantId);

        using var suspend = await app.PostAsync($"/{tenant.TenantId}/suspend");
        other.Time.Advance(TimeSpan.FromSeconds(1));
        using var during = await other.WorkInAsync(tenant.TenantId);

        await before.AssertStatusAsync(HttpStatusCode.OK);
        await during.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Suspending_twice_changes_nothing_and_an_unknown_tenant_is_not_found()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());

        using var first = await app.PostAsync($"/{tenant.TenantId}/suspend");
        using var second = await app.PostAsync($"/{tenant.TenantId}/suspend");
        using var unknown = await app.PostAsync($"/{TenantId.New(app.Time)}/suspend");

        Assert.Equal(first.AssertETag(), second.AssertETag());
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "tenants.not-found");
    }
}
