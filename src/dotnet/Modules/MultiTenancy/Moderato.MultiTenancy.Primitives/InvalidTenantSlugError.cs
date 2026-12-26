using Moderato.Results;

namespace Moderato.MultiTenancy.Primitives;

/// <summary>The value does not match <see cref="TenantSlug.Pattern"/>.</summary>
public sealed record InvalidTenantSlugError() : InvalidError("tenancy.tenant-slug-invalid");
