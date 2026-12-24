using Moderato.Results;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>The tenant admins of the scope's tenant, for the app's own code such as a sign-up. It checks no permission:
/// the caller decides who may call it. Only with <c>ManageRoles</c> and users per tenant.</summary>
public interface ITenantAdmins
{
    /// <summary>Makes a user of the tenant tenant admin; a user who is one already stays one.</summary>
    /// <param name="appUserId">The user, such as one just created with <c>UserManager</c>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="InvalidOperationException">The scope is in no tenant.</exception>
    Task<Result<AddTenantAdminError>> AddAsync(Guid appUserId, CancellationToken cancellationToken);

    /// <summary>Names the first admin by e-mail address: the first sign-in with it, verified by the identity provider,
    /// becomes tenant admin, whatever the sign-in policy says. Naming again replaces the address; once the tenant has
    /// an admin the name no longer works.</summary>
    /// <exception cref="InvalidOperationException">The scope is in no tenant.</exception>
    Task<Result<InvalidAdminEmailError>> NameFirstAsync(string email, CancellationToken cancellationToken);
}

/// <summary>Why <see cref="ITenantAdmins.AddAsync"/> changed nothing.</summary>
public union AddTenantAdminError(
    UserNotFoundError,
    TooManyRolesError);

/// <summary>This is not an e-mail address.</summary>
public sealed record InvalidAdminEmailError() : InvalidError("identity.admin-email-invalid");

/// <summary>The change would leave the tenant without a tenant admin: make somebody else tenant admin first.</summary>
public sealed record LastTenantAdminError() : RuleViolationError("identity.last-tenant-admin");
