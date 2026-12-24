using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy.Tests;

public sealed class ConvertingTheTenantColumn
{
    private readonly TenantIdConverter _converter = new();

    [Fact]
    public void Stores_the_guid_of_the_tenant_and_reads_it_back()
    {
        var tenantId = TenantId.Parse(TestTenants.Acme, null);

        var stored = _converter.ConvertToProvider(tenantId);

        Assert.Equal(Guid.Parse(TestTenants.Acme), stored);
        Assert.Equal(tenantId, _converter.ConvertFromProvider(stored));
    }
}
