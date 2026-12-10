using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.MultiTenancy.Tests;

public sealed class ATenantContextAccessor
{
    private static readonly TenantId Acme = new("acme");

    [Fact]
    public void Is_in_host_scope_until_a_tenant_is_set() => Assert.True(new TenantContextAccessor().IsHostScope);

    [Fact]
    public void Holds_the_tenant_once_set()
    {
        var accessor = new TenantContextAccessor();

        accessor.Set(Acme);

        Assert.Equal(Acme, accessor.TenantId);
    }

    [Fact]
    public void Accepts_the_same_tenant_again()
    {
        var accessor = new TenantContextAccessor();
        accessor.Set(Acme);

        accessor.Set(new TenantId("acme"));

        Assert.Equal(Acme, accessor.TenantId);
    }

    [Fact]
    public void Refuses_another_tenant_once_set()
    {
        var accessor = new TenantContextAccessor();
        accessor.Set(Acme);

        Assert.Throws<InvalidOperationException>(() => accessor.Set(new TenantId("globex")));
    }

    [Fact]
    public void Rejects_the_default_tenant_id() => Assert.Throws<ArgumentException>(() => new TenantContextAccessor().Set(default));

    [Fact]
    public void Is_the_tenant_context_of_its_scope_only()
    {
        using var provider = new ServiceCollection().AddModeratoMultiTenancy().BuildServiceProvider(validateScopes: true);
        using var tenantScope = provider.CreateScope();
        using var otherScope = provider.CreateScope();

        tenantScope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(Acme);

        Assert.Equal(Acme, tenantScope.ServiceProvider.GetRequiredService<ITenantContext>().TenantId);
        Assert.True(otherScope.ServiceProvider.GetRequiredService<ITenantContext>().IsHostScope);
    }
}
