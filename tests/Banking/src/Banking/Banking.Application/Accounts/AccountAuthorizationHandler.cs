using Banking.Application.Contracts;
using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Moderato.Authorization;

namespace Banking.Application.Accounts;

// <snippet:account-authorization-handler>
// One rule for every caller of a handler (HTTP, message, job); the module registers it as IAuthorizationHandler (scoped).
/// <summary>Staff with <c>banking.accounts.read</c> read every account; the holder's online banking user reads their own.</summary>
/// <param name="customers">The customers, to find the holder.</param>
public sealed class AccountAuthorizationHandler(ICustomerRepository customers)
    : AuthorizationHandler<OperationAuthorizationRequirement, Account>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Account resource)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);
        ArgumentNullException.ThrowIfNull(resource);

        if (requirement != AccountOperations.Read)
            return;

        if (context.User.HasPermission(BankingPermissions.AccountsRead) || await IsHolderAsync(context, resource))
            context.Succeed(requirement);
    }

    private async Task<bool> IsHolderAsync(AuthorizationHandlerContext context, Account account) =>
        context.User.FindUserId() is { } userId
        && string.Equals((await customers.GetAsync(account.CustomerId, CancellationToken.None))?.OnlineBankingUserId, userId, StringComparison.Ordinal);
}
// </snippet:account-authorization-handler>
