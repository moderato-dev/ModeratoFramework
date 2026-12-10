using Moderato.MultiTenancy.Abstractions;

namespace Moderato.EntityFrameworkCore.MultiTenancy.Tests.Fixtures;

/// <summary>A scope's tenant context; <see langword="null"/> = host scope.</summary>
public sealed class FixedTenantContext(TenantId? tenantId) : ITenantContext
{
    public TenantId? TenantId => tenantId;
}

public static class Tenants
{
    public static readonly TenantId Acme = new("acme");
    public static readonly TenantId Globex = new("globex");
}
