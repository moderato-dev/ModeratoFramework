# Moderato.Contracts

Paging contracts for list endpoints and the integration-event marker. BCL only.

## Install
1. `<PackageReference Include="Moderato.Contracts" />` (or via `Moderato.Layer.Contracts`)
2. No registration.

## Use
```csharp
public sealed record EligibleCustomersQuery : PageRequest
{
    public bool OnlyActive { get; init; }
}

var page = PagedResult.Create<string>(["a"], page: 2, pageSize: 1, totalItems: 3);   // TotalPages = 3
var answered = PagedResult.Create<string>(["a"], new PageRequest { Page = 3, PageSize = 1 }, totalItems: 3);

public sealed record AccountOpenedIntegrationEvent(Guid AccountId) : IIntegrationEvent<AccountOpenedIntegrationEvent>
{
    public static string MessageType => "banking.account-opened.v1";   // wire name: <module>.<kebab-name>.v<n> (MOD0601)
}
```

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`PageRequest.Page`|1|`[Range(1, int.MaxValue)]`|
|`PageRequest.PageSize`|25|`[Range(1, 100)]`; beyond → 400 through validation|
|`PageRequest.MaxPageSize`|100|Constant (also `DefaultPage`, `DefaultPageSize`)|

## Rules
- `PagedResult<T>`: `Items`, `Page`, `PageSize`, `TotalItems` (long), `TotalPages` (0 without items).
- A page out of range is an empty list with correct metadata, not an error. Handlers pass the empty list to `PagedResult.Create`.
- Every contract property has `/// <example>` (convention test on the generated OpenAPI).
- The factory is on the non-generic `PagedResult` (CA1000), so `T` is inferred where possible.
- [API: paging](../../dotnet-backend/references/api.md)
- [Convention tests](../../dotnet-testing/references/convention-tests.md)
