using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Contracts;

/// <summary>No tenant has this ID.</summary>
/// <param name="TenantId">The ID.</param>
public sealed record TenantNotFoundError(TenantId TenantId) : NotFoundError("tenants.not-found");

/// <summary>A tenant with this ID exists already.</summary>
/// <param name="TenantId">The ID.</param>
public sealed record TenantExistsError(TenantId TenantId) : StateConflictError("tenants.exists");

/// <summary>The request has no tenant of its own (a platform request): there is no own profile to read or change.</summary>
public sealed record NoOwnTenantError() : NotFoundError("tenants.no-own-tenant");

/// <summary>The name is empty or too long.</summary>
public sealed record InvalidTenantNameError() : InvalidError("tenants.name-invalid");

/// <summary>The app keeps no tenant admins: no identity module with <c>ManageRoles</c>.</summary>
public sealed record FirstAdminNotSupportedError() : RuleViolationError("tenants.first-admin-not-supported");

/// <summary>The app keeps no users per tenant: no identity module with <c>ManageRoles</c> and
/// <c>UseUsersPerTenant</c>.</summary>
public sealed record TenantUsersNotSupportedError() : RuleViolationError("tenants.users-not-supported");

/// <summary>Another tenant uses the slug, or still holds it after a rename.</summary>
/// <param name="Slug">The slug.</param>
public sealed record TenantSlugTakenError(TenantSlug Slug) : StateConflictError("tenants.slug-taken");

/// <summary>No tenant holds this slug.</summary>
/// <param name="Slug">The slug.</param>
public sealed record TenantSlugNotFoundError(TenantSlug Slug) : NotFoundError("tenants.slug-not-found");

/// <summary>The slug is the current one of a tenant: only a former slug can be released.</summary>
/// <param name="Slug">The slug.</param>
public sealed record TenantSlugInUseError(TenantSlug Slug) : RuleViolationError("tenants.slug-in-use");

/// <summary>The contact address is not an email address.</summary>
public sealed record InvalidTenantContactError() : InvalidError("tenants.contact-invalid");
