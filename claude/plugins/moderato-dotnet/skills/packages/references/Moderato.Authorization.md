# Moderato.Authorization

Resource-based authorization in the application layer: the handler loads the resource and asks `IAuthorizationService`; the rule lives in one `AuthorizationHandler<OperationAuthorizationRequirement, TResource>`. A user is checked over HTTP; a message or job runs as a system actor with full rights within its tenant (ADR-0068). Host-neutral (`Microsoft.AspNetCore.Authorization`, not the web framework). Why: ADR-0049, ADR-0068.

## Install
1. `<PackageReference Include="Moderato.Authorization" />` (or via `Moderato.Layer.Application`)
2. Module `Install`: `services.AddPermissions(<M>Permissions.All)` (adds the authorization core and the rule for system actors, `AddSystemActorAuthorization()`), then `services.AddScoped<IAuthorizationHandler, AccountAuthorizationHandler>()`.

## Use
<!-- snippet: account-operations account-authorization-handler get-account-handler -->
```csharp
// Banking.Application/Accounts/AccountOperations.cs
public static class AccountOperations
{
    public static OperationAuthorizationRequirement Read { get; } = new() { Name = nameof(Read) };
}

// Banking.Application/Accounts/AccountAuthorizationHandler.cs — One rule for every user, whichever use case asks; the module registers it as IAuthorizationHandler (scoped).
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

// Banking.Application/Accounts/GetAccountHandler.cs — The handler authorizes the loaded account: a user by the rule, a message or job as a system actor of the tenant.
public sealed record GetAccountQuery(AccountId AccountId) : IQuery<Result<AccountResponse, AccountErrors.NotFound>>;

public sealed class GetAccountHandler(
    IAccountRepository accounts,
    ICurrentUser user,
    IAuthorizationService authorization
) : IQueryHandler<GetAccountQuery, Result<AccountResponse, AccountErrors.NotFound>>
{
    public async Task<Result<AccountResponse, AccountErrors.NotFound>> HandleAsync(
        GetAccountQuery query,
        CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(query.AccountId, cancellationToken);
        if (account is null || !await authorization.CanAsync(user.Principal, account, AccountOperations.Read))
            return new AccountErrors.NotFound(query.AccountId);

        return account.ToResponse();
    }
}
```

|Member|Meaning|
|-|-|
|`IAuthorizationService.CanAsync(user, resource, operation)`|`Task<bool>`: a handler succeeded `operation` on `resource`|
|`ClaimsPrincipal.HasPermission(permission, claimType = "permission")`|The authenticated principal carries the permission claim; a system actor has every permission except `tenants.*`|
|`ClaimsPrincipal.IsWithinPermissionLimit(permission)`|Whether the calling application may use it at all (claim `ModeratoClaimTypes.PermissionLimit`, only with an access token); for code that reads the user's rights from somewhere else|
|`ClaimsPrincipal.FindUserId()`|First of `moderato:user-id` (= `ICurrentUser.UserId`, from `CurrentUserOptions.UserIdClaimTypes`), `NameIdentifier`, `sub` (authenticated identities); `null` when anonymous|
|`[OnlyInApp]`|On a handler: only a person does this, in the app; no tool for AI clients and no access token reaches it ([critical actions](../../../../moderato-engineering/skills/security/references/critical-actions.md))|
|`ModeratoClaimTypes.Permission` · `CurrentUserId` · `UserId`|`permission` · `moderato:user-id` · `[NameIdentifier, sub]`|

## Behaviour
|Case|Result|
|-|-|
|No handler for the resource, or none succeeds|`false`|
|Anonymous principal|`HasPermission` `false`, `FindUserId` `null`|
|Message or job (`ICurrentUser.Principal` = its system actor)|Every resource check succeeds. The tenant filter still applies: another tenant's resource is not found|
|Principal of a system actor from another scope (another tenant)|Refused, whatever the rule says|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`claimType` of `HasPermission`|`permission`|Pass `PermissionOptions.ClaimType` when the app changed it|

## Rules
- Check the user's permission before the use case sends a message or plans a job: nothing checks it afterwards.
- [API: object-level checks](../../dotnet-backend/references/api.md)
- [Platform: authorization](../../dotnet-backend/references/platform.md)
- Never call `IAuthorizationService` inside an authorization handler (circular); read the claims (`HasPermission`).
