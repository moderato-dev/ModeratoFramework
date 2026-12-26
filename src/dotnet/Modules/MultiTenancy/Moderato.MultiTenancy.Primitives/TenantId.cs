using Moderato.StronglyTypedValues;

namespace Moderato.MultiTenancy.Primitives;

/// <summary>Identifies a tenant for its whole life: a time-ordered GUID (<c>New(TimeProvider)</c>), on every
/// tenant-owned row and in headers and messages. Never show it to people: that is the <see cref="TenantSlug"/>
/// (ADR-0064). Text is the GUID's <c>D</c> format.</summary>
/// <param name="Value">The GUID.</param>
[StronglyTypedId(GuidKind.V7)]
public readonly partial record struct TenantId(Guid Value);
