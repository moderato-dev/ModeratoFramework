using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Abstractions;

/// <summary>A tenant as the <see cref="ITenantCatalog"/> knows it.</summary>
/// <param name="Id">The tenant ID.</param>
/// <param name="Name">The display name, for administration.</param>
public sealed record TenantInfo(TenantId Id, string Name);
