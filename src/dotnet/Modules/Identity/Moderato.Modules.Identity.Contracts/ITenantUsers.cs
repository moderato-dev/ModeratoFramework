using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Queries;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Results;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>The users of the scope's tenant, for a platform administrator who manages them from outside the tenant. It
/// checks no permission: the caller decides who may call it. Only with users per tenant.</summary>
public interface ITenantUsers
{
    /// <summary>The users of the tenant, by name.</summary>
    /// <exception cref="InvalidOperationException">The scope is in no tenant.</exception>
    Task<PagedResult<UserListItem>> SearchAsync(UsersQuery query, CancellationToken cancellationToken);

    /// <summary>Disables a user: no sign-in, and the session ends. The last tenant admin stays enabled.</summary>
    /// <exception cref="InvalidOperationException">The scope is in no tenant.</exception>
    Task<Result<SwitchTenantUserError>> DisableAsync(Guid appUserId, CancellationToken cancellationToken);

    /// <summary>Lets a disabled user in again.</summary>
    /// <exception cref="InvalidOperationException">The scope is in no tenant.</exception>
    Task<Result<SwitchTenantUserError>> EnableAsync(Guid appUserId, CancellationToken cancellationToken);
}

/// <summary>Why <see cref="ITenantUsers"/> changed nothing.</summary>
public union SwitchTenantUserError(
    UserNotFoundError,
    LastTenantAdminError,
    ConcurrencyConflictError);
