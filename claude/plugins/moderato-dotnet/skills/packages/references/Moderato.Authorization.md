# Moderato.Authorization

Resource-based authorization in the application layer: the handler loads the resource and asks `IAuthorizationService`; the rule lives in one `AuthorizationHandler<OperationAuthorizationRequirement, TResource>`. Same answer over HTTP, in a message and in a job. Host-neutral (`Microsoft.AspNetCore.Authorization`, not the web framework). Why: ADR-0049.

## Install
1. `<PackageReference Include="Moderato.Authorization" />` (or via `Moderato.Layer.Application`)
2. Module `Install`: `services.AddPermissions(<M>Permissions.All)` (adds the authorization core), then `services.AddScoped<IAuthorizationHandler, AccountAuthorizationHandler>()`.

## Use
<!-- snippet: account-operations account-authorization-handler get-account-handler -->
```csharp
// Banking.Application/Accounts/AccountOperations.cs
public static class AccountOperations
{
    public static OperationAuthorizationRequirement Read { get; } = new() { Name = nameof(Read) };
}

// Banking.Application/Accounts/AccountAuthorizationHandler.cs — One rule for every caller of a handler (HTTP, message, job); the module registers it as IAuthorizationHandler (scoped).
public sealed class AccountAuthorizationHandler(ICustomerRepository customers)
    : AuthorizationHandler<OperationAuthorizationRequirement, Account>
{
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

// Banking.Application/Accounts/GetAccount/GetAccountHandler.cs — The handler authorizes the loaded account: the same answer over HTTP, in a message and in a job.
public sealed class GetAccountHandler(
    IAccountRepository accounts,
    ICurrentUser user,
    IAuthorizationService authorization)
{
    public async Task<Result<AccountResponse, AccountNotFoundError>> HandleAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null || !await authorization.CanAsync(user.Principal, account, AccountOperations.Read))
            return new AccountNotFoundError(accountId);

        return account.ToResponse();
    }
}
```

|Member|Meaning|
|-|-|
|`IAuthorizationService.CanAsync(user, resource, operation)`|`Task<bool>`: a handler succeeded `operation` on `resource`|
|`ClaimsPrincipal.HasPermission(permission, claimType = "permission")`|The authenticated principal carries the permission claim|
|`ClaimsPrincipal.FindUserId()`|First of `moderato:user-id` (= `ICurrentUser.UserId`, from `CurrentUserOptions.UserIdClaimTypes`), `NameIdentifier`, `sub` (authenticated identities); `null` when anonymous|
|`ModeratoClaimTypes.Permission` · `CurrentUserId` · `UserId`|`permission` · `moderato:user-id` · `[NameIdentifier, sub]`|

## Behaviour
|Case|Result|
|-|-|
|No handler for the resource, or none succeeds|`false`|
|Anonymous principal|`HasPermission` `false`, `FindUserId` `null`|
|Message or job (`ICurrentUser.Principal` restored)|User ID only: an owner rule answers as over HTTP; a permission rule denies (permissions never travel; #221)|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`claimType` of `HasPermission`|`permission`|Pass `PermissionOptions.ClaimType` when the app changed it|

## Rules
- [API: object-level checks](../../dotnet-backend/references/api.md)
- [Platform: authorization](../../dotnet-backend/references/platform.md)
- Never call `IAuthorizationService` inside an authorization handler (circular); read the claims (`HasPermission`).
