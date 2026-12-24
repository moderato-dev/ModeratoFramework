using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Abstractions.Tests;

public sealed class ATenantContext
{
    private sealed class FixedTenantContext(
        TenantId? tenantId
    ) : ITenantContext
    {
        public TenantId? TenantId { get; } = tenantId;
    }

    [Fact]
    public void Is_in_tenant_scope_when_it_has_a_tenant() =>
        Assert.False(new FixedTenantContext(TenantId.Parse(TestTenants.Acme, null)).IsHostScope);

    [Fact]
    public void Is_in_host_scope_without_a_tenant() => Assert.True(new FixedTenantContext(null).IsHostScope);

    [Fact]
    public void Returns_the_required_tenant_in_tenant_scope() =>
        Assert.Equal(
            TenantId.Parse(TestTenants.Acme, null),
            new FixedTenantContext(TenantId.Parse(TestTenants.Acme, null)).RequiredTenantId);

    [Fact]
    public void Refuses_the_required_tenant_in_host_scope()
    {
        ITenantContext context = new FixedTenantContext(null);

        var error = Assert.Throws<InvalidOperationException>(() => context.RequiredTenantId);

        Assert.Contains("host scope", error.Message, StringComparison.Ordinal);
    }
}
