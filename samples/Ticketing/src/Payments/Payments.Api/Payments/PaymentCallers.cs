using System.Security.Claims;
using Payments.Application.Contracts;
using Payments.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Moderato.Context;

namespace Payments.Api.Payments;

/// <summary>Who calls a payment endpoint (<see cref="PaymentAccess"/>): the object-level check is decided here, the handler applies it.</summary>
internal static class PaymentCallers
{
    /// <summary>The caller may read every payment (back office), else only their own orders' payments.</summary>
    public static async Task<PaymentAccess> ReaderAsync(ICurrentUser user, ClaimsPrincipal principal, IAuthorizationService authorization) =>
        new(user.UserId, (await authorization.AuthorizeAsync(principal, PaymentsPermissions.Read)).Succeeded);
}
