using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Abstractions;

/// <summary>A tenant as the <see cref="ITenantCatalog"/> knows it.</summary>
/// <param name="Id">The tenant ID: the key, never changes.</param>
/// <param name="Slug">The readable name in URLs, logs and tools; unique, can change.</param>
/// <param name="Name">The display name, for administration.</param>
public sealed record TenantInfo(TenantId Id, TenantSlug Slug, string Name);
