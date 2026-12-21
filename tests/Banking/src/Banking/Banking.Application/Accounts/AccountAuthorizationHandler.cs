using Banking.Application.Contracts;
using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Moderato.Authorization;

namespace Banking.Application.Accounts;

// <snippet:account-authorization-handler>
// One rule for every caller of a handler (HTTP, message, job); the module registers it as IAuthorizationHandler
// (scoped).
public sealed class AccountAuthorizationHandler(
    ICustomerRepository customers
) : AuthorizationHandler<OperationAuthorizationRequirement, Account>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Account resource)
    {
        if (requirement != AccountOperations.Read)
            return;

        if (context.User.HasPermission(BankingPermissions.AccountsRead) || await IsHolderAsync(context, resource))
            context.Succeed(requirement);
    }

    private async Task<bool> IsHolderAsync(AuthorizationHandlerContext context, Account account) =>
        context.User.FindUserId() is { } userId
        && string.Equals(
            (await customers.GetAsync(account.CustomerId, CancellationToken.None))?.OnlineBankingUserId,
            userId,
            StringComparison.Ordinal);
}
// </snippet:account-authorization-handler>
