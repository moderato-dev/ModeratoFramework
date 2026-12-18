using Microsoft.Extensions.Configuration;
using ModeratoApp.FlowTests.Fixtures;

namespace ModeratoApp.FlowTests;

/// <summary>The tenant names live in the settings (the <c>tenants</c> template parameter); a flow never spells one.</summary>
public sealed class NamingTheTenantsOnce
{
    private static readonly IConfiguration Settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Moderato:MultiTenancy:Tenants:0:Id"] = "first",
        ["Moderato:MultiTenancy:Tenants:1:Id"] = "second",
        ["Moderato:MultiTenancy:Tenants:2:Id"] = "third",
    }).Build();

    [Fact]
    public void The_tenant_is_the_first_configured_tenant() =>
        Assert.Equal("first", ConfiguredTenants.First(Settings));

    [Fact]
    public void OtherTenant_is_the_second_configured_tenant() =>
        Assert.Equal("second", ConfiguredTenants.Second(Settings));
}
