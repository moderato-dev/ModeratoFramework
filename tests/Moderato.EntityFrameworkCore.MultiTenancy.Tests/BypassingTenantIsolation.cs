using Moderato.EntityFrameworkCore.MultiTenancy.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.MultiTenancy.Tests;

/// <summary>
/// The only way past the tenant filter and write guard: <c>BypassForHostMaintenance(reason)</c>, in host scope, with a
/// reason, disposed when done. Greppable, so every use is visible in review.
/// </summary>
public sealed class BypassingTenantIsolation
{
    [Fact]
    public void Is_off_by_default() => Assert.False(new TenantIsolation(new FixedTenantContext(null)).IsBypassed);

    [Fact]
    public void Lasts_until_disposed()
    {
        var isolation = new TenantIsolation(new FixedTenantContext(null));

        using (isolation.BypassForHostMaintenance("Tenant data migration 0003"))
        {
            Assert.True(isolation.IsBypassed);
        }

        Assert.False(isolation.IsBypassed);
    }

    [Fact]
    public void Is_refused_in_a_tenant_scope()
    {
        var isolation = new TenantIsolation(new FixedTenantContext(Tenants.Acme));

        Assert.Throws<InvalidOperationException>(() => isolation.BypassForHostMaintenance("Read another tenant"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Needs_a_reason(string reason) =>
        Assert.Throws<ArgumentException>(
            () => new TenantIsolation(new FixedTenantContext(null)).BypassForHostMaintenance(reason));

    [Fact]
    public void Cannot_be_nested()
    {
        var isolation = new TenantIsolation(new FixedTenantContext(null));
        using var outer = isolation.BypassForHostMaintenance("Outer");

        Assert.Throws<InvalidOperationException>(() => isolation.BypassForHostMaintenance("Inner"));
    }
}
