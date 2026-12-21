using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Abstractions;

/// <summary>
/// The tenant of the current DI scope, read-only. Set once per scope by the edge that resolves it (HTTP request,
/// message, job). <see cref="TenantId"/> <see langword="null"/> = host scope: no tenant (startup, tenant management,
/// cross-tenant administration). Domain and application code never use it; infrastructure does (database filter, outbox
/// envelope).
/// </summary>
public interface ITenantContext
{
    /// <summary>The tenant of this scope, or <see langword="null"/> in host scope.</summary>
    TenantId? TenantId { get; }
}
