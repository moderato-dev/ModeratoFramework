using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Moderato.Authorization;

/// <summary>
/// Resource-based authorization in a handler: the rule lives in an
/// <c>AuthorizationHandler&lt;OperationAuthorizationRequirement, TResource&gt;</c>.
/// </summary>
public static class AuthorizationServiceExtensions
{
    /// <summary>
    /// Whether <paramref name="user"/> may perform <paramref name="operation"/> on <paramref name="resource"/>.
    /// </summary>
    /// <param name="authorization">The authorization service.</param>
    /// <param name="user">The principal, <c>ICurrentUser.Principal</c>.</param>
    /// <param name="resource">The loaded resource, e.g. an order.</param>
    /// <param name="operation">The operation, e.g. <c>OrderOperations.Read</c>.</param>
    /// <returns><see langword="true"/> when a handler succeeded the operation and none failed it.</returns>
    public static async Task<bool> CanAsync(
        this IAuthorizationService authorization,
        ClaimsPrincipal user,
        object resource,
        OperationAuthorizationRequirement operation)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(operation);
        return (await authorization.AuthorizeAsync(user, resource, operation).ConfigureAwait(false)).Succeeded;
    }
}
