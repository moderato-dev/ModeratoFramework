using Moderato.Auditing.Abstractions;
using Moderato.Modules.Tenants.Tests.Fixtures;

namespace Moderato.Modules.Tenants.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AuditingTenants(
    TenantsDatabase database
) : IClassFixture<TenantsDatabase>
{
    [Fact]
    public async Task Every_action_is_recorded_with_who_did_it()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var old = TenantsApp.NewSlug("old");
        var tenant = await app.CreateTenantAsync(old);
        app.Time.Advance(TimeSpan.FromSeconds(1));
        await app.RenamedAsync(tenant, TenantsApp.NewSlug("new"));
        app.Time.Advance(TimeSpan.FromSeconds(1));
        using var suspend = await app.PostAsync($"/{tenant.TenantId}/suspend");
        app.Time.Advance(TimeSpan.FromSeconds(1));
        using var resume = await app.PostAsync($"/{tenant.TenantId}/resume");
        app.Time.Advance(TimeSpan.FromSeconds(1));
        using var release = await app.ReleaseAsync(old);

        var tenantRecords = await app.AuditOfAsync("tenant", tenant.TenantId.ToString());
        var slugRecords = await app.AuditOfAsync("tenant-slug", old);

        Assert.Equal(
            ["audit.tenants.resumed", "audit.tenants.suspended", "audit.tenants.renamed", "audit.tenants.created"],
            tenantRecords.Where(record => record.ScopeKey != "audit.tenants.slug-released").Select(r => r.ScopeKey));
        Assert.Equal(("audit.tenants.slug-released", "deleted"), (slugRecords[0].ScopeKey, slugRecords[0].Action));
        Assert.All(tenantRecords.Concat(slugRecords), record => Assert.Equal("platform-admin", record.UserId));
    }

    [Fact]
    public async Task Suspending_and_resuming_are_security_events_of_the_tenant_once_per_change()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());

        using var suspend = await app.PostAsync($"/{tenant.TenantId}/suspend");
        using var again = await app.PostAsync($"/{tenant.TenantId}/suspend");
        using var resume = await app.PostAsync($"/{tenant.TenantId}/resume");

        Assert.Equal(
            [
                (SecurityEventKeys.TenantSuspended, tenant.TenantId.Value, "platform-admin"),
                (SecurityEventKeys.TenantResumed, tenant.TenantId.Value, "platform-admin"),
            ],
            app.SecurityEvents.All.Select(e => (e.Key, e.TenantId!.Value, e.UserId!)));
    }
}
