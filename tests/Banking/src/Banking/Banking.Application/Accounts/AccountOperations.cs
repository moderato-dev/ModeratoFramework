using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Banking.Application.Accounts;

// <snippet:account-operations>
/// <summary>What a caller does with an account; <see cref="AccountAuthorizationHandler"/> decides who may.</summary>
public static class AccountOperations
{
    /// <summary>Read the account.</summary>
    public static OperationAuthorizationRequirement Read { get; } = new() { Name = nameof(Read) };
}
// </snippet:account-operations>
