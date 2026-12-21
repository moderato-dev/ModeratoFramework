using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Banking.Application.Accounts;

// <snippet:account-operations>
public static class AccountOperations
{
    public static OperationAuthorizationRequirement Read { get; } = new() { Name = nameof(Read) };
}
// </snippet:account-operations>
