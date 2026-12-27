# Moderato.Contracts

The contract of use-case handlers, paging and sorting for list endpoints, the origin of a setting, shared string lengths and the integration-event marker. BCL only.

## Install
1. `<PackageReference Include="Moderato.Contracts" />` (or via `Moderato.Layer.Contracts`, `Moderato.Layer.Domain.Shared`)
2. No registration.

## Use
```csharp
public sealed record EligibleCustomersQuery : PageRequest, IQuery<PagedResult<CustomerLookupItem>>
{
    public bool OnlyActive { get; init; }
}

var page = PagedResult.Create<string>(["a"], page: 2, pageSize: 1, totalItems: 3);   // TotalPages = 3
var answered = PagedResult.Create<string>(["a"], new PageRequest { Page = 3, PageSize = 1 }, totalItems: 3);

[Required, MaxLength(StringLengths.Name)] public required string Name { get; init; }   // contract, domain check, mapping, migration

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
|`SortDirection`|`Ascending`|`Ascending`, `Descending` (strings on the wire); beside the list's own enum of sort columns ([api](../../dotnet-backend/references/api.md))|
|`StringLengths`|`Code` 64 · `Name` 128 · `Email` 256 · `Description` 2000 · `Url` 2048 · `Default` 256|Max lengths of text; `Default` = every unconfigured `string` column ([data access](../../dotnet-backend/references/data-access.md))|

`SettingOrigin` (`SetIn`, `LockedBy`: `SettingSource` = `App`, `Platform`, `Tenant`): why a setting has its value, in the response of a settings screen; from `SettingState.ToOrigin()` ([Moderato.Settings.Abstractions](Moderato.Settings.Abstractions.md)).

## Rules
- Every use-case handler implements `IQueryHandler<TQuery, TResult>` (`TQuery : IQuery<TResult>`) or `ICommandHandler<TCommand, TResult>`: one `HandleAsync(input, ct)` ([handlers](../../dotnet-backend/references/architecture.md#handlers), ADR-0072).
- Text lengths come from `StringLengths`; a module constant (`<Entity>Constants`) only where a length differs.
- `PagedResult<T>`: `Items`, `Page`, `PageSize`, `TotalItems` (long), `TotalPages` (0 without items).
- A page out of range is an empty list with correct metadata, not an error. Handlers pass the empty list to `PagedResult.Create`.
- Every contract property has `/// <example>` (convention test on the generated OpenAPI).
- The factory is on the non-generic `PagedResult` (CA1000), so `T` is inferred where possible.
- [API: paging](../../dotnet-backend/references/api.md)
- [Convention tests](../../dotnet-testing/references/convention-tests.md)
