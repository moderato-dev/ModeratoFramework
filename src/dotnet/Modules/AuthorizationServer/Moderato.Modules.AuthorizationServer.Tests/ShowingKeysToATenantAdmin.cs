using Moderato.Modules.AuthorizationServer.Management;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units.Primitives;

namespace Moderato.Modules.AuthorizationServer.Tests;

public sealed class ShowingKeysToATenantAdmin
{
    private static readonly TenantId Acme = TenantId.Parse("0193a000-0000-7000-8000-0000000000a1", null);
    private static readonly TenantId Other = TenantId.Parse("0193a000-0000-7000-8000-0000000000b2", null);
    private static readonly UnitId Core = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000001"));

    private static PersonalKeyInfo Key(params TenantId[] tenants) => new(
        Guid.NewGuid(),
        "Factory",
        "mod_pk_ab",
        ["read"],
        tenants,
        DateTimeOffset.UnixEpoch,
        DateTimeOffset.UnixEpoch,
        null)
    {
        Units = [Core],
    };

    [Fact]
    public void The_units_of_a_key_of_that_tenant_are_shown()
    {
        var seen = Key(Acme).SeenIn(PersonalKeyScope.OfTenant(Acme));

        Assert.Equal([Core], seen.Units);
    }

    [Fact]
    public void The_units_of_a_key_that_also_works_in_another_tenant_are_hidden_with_that_tenant()
    {
        var seen = Key(Acme, Other).SeenIn(PersonalKeyScope.OfTenant(Acme));

        Assert.Equal([Acme], seen.Tenants);
        Assert.Empty(seen.Units);
    }

    [Fact]
    public void The_platform_sees_all_units()
    {
        Assert.Equal([Core], Key(Acme, Other).SeenIn(PersonalKeyScope.Platform).Units);
    }
}
