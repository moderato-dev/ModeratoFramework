using Microsoft.Extensions.Configuration;
using Moderato.MultiTenancy;
using ModeratoApp.FlowTests.Fixtures;

namespace ModeratoApp.FlowTests;

/// <summary>
/// The tenant names live in the settings (the <c>tenants</c> template parameter); a flow never spells one.
/// </summary>
public sealed class NamingTheTenantsOnce
{
    private static readonly IConfiguration Settings = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ConfiguredTenants.Key(0, nameof(TenantOptions.Id))] = "first",
            [ConfiguredTenants.Key(1, nameof(TenantOptions.Id))] = "second",
            [ConfiguredTenants.Key(2, nameof(TenantOptions.Id))] = "third",
        })
        .Build();

    [Fact]
    public void The_tenant_is_the_first_configured_tenant() =>
        Assert.Equal("first", ConfiguredTenants.First(Settings));

    [Fact]
    public void OtherTenant_is_the_second_configured_tenant() =>
        Assert.Equal("second", ConfiguredTenants.Second(Settings));
}
