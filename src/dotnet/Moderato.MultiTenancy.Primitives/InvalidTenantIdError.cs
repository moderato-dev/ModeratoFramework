using Moderato.Results;

namespace Moderato.MultiTenancy.Primitives;

/// <summary>The value does not match <see cref="TenantId.Pattern"/>.</summary>
public sealed record InvalidTenantIdError() : InvalidError("tenancy.tenant-id-invalid");
