using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy.Tests.Fixtures;

/// <summary>A scope's tenant context; <see langword="null"/> = host scope.</summary>
public sealed class FixedTenantContext(
    TenantId? tenantId
) : ITenantContext
{
    public TenantId? TenantId => tenantId;
}

public static class Tenants
{
    public static readonly TenantId Acme = TenantId.From("acme");
    public static readonly TenantId Globex = TenantId.From("globex");
}
