using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy.Tests;

/// <summary>
/// <see cref="TenantIdConverter"/> stores the value as is and trusts what it reads back (ADR-0042: stored values were
/// validated on the way in), so a legacy row never makes a query throw.
/// </summary>
public sealed class ConvertingTheTenantColumn
{
    private readonly TenantIdConverter _converter = new();

    [Fact]
    public void Stores_the_tenant_ID_value()
    {
        Assert.Equal("acme", _converter.ConvertToProvider(TenantId.From("acme")));
    }

    [Fact]
    public void Reads_a_stored_value_without_validating_it_again()
    {
        var tenantId = Assert.IsType<TenantId>(_converter.ConvertFromProvider("Legacy Tenant"));

        Assert.Equal("Legacy Tenant", tenantId.Value);
    }
}
