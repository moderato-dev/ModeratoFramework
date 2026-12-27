using Microsoft.Extensions.DependencyInjection;
//#if (tenantDb && appUsers)
using Moderato.AspNetCore.Identity;
//#endif
using Moderato.MultiTenancy.Abstractions;
using ModeratoApp.FlowTests.Fixtures;
using ModeratoApp.Host.Seeding;

namespace ModeratoApp.FlowTests.Seeding;

[Trait("Category", "slow")]
public sealed class SeedingTheDemoData(
    ModeratoAppApi api
) : IClassFixture<ModeratoAppApi>
{
    [Fact]
    public async Task Seeding_twice_leaves_every_tenant_once()
    {
        var cancellation = TestContext.Current.CancellationToken;

        await DemoData.SeedAsync(api.Factory.Services, cancellation);
        await DemoData.SeedAsync(api.Factory.Services, cancellation);

        var tenants = await api.Factory.Services.GetRequiredService<ITenantCatalog>().GetAllAsync(cancellation);
        Assert.Single(tenants, tenant => $"{tenant.Id}" == api.Tenant);
    }
//#if (tenantDb && appUsers)

    [Fact]
    public async Task The_platform_administrator_has_the_role_of_the_platform()
    {
        await DemoData.SeedAsync(api.Factory.Services, TestContext.Current.CancellationToken);

        await using var scope = api.Factory.Services.CreateAsyncScope();
        var permissions = await scope.ServiceProvider.GetRequiredService<IRolePermissions>().GetAsync(
            [ModeratoApp.Host.Roles.PlatformRole.Name],
            TestContext.Current.CancellationToken);
        Assert.Contains("tenants.read", permissions);
    }
//#endif
}
