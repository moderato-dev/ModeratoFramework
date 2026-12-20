# ADR-0049: Resource-based authorization in the handler, one rule per resource

Proposed · security · 2026-12-20

## Context
- #211: Ticketing decided order access in the endpoint (`OrderCallers`, `OrderAccess`); a message or job calling the same handler got another answer.
- ADR-0039 settles permissions (granularity, names, role providers); it says nothing on checks against one loaded resource (an order, an account).
- ASP.NET Core has the native tool: `IAuthorizationService` + `AuthorizationHandler<OperationAuthorizationRequirement, TResource>`; it lives in `Microsoft.AspNetCore.Authorization`, which needs no web host.
- A message or job carries the user ID in its context (`Moderato.Context`), not the user's claims.

## Decision
**Where**
|Check|Where|How|
|-|-|-|
|Whole endpoint (may call this use case)|Endpoint|`RequireAuthorization(permission)` / `RequireAnyPermission`; OpenAPI shows it|
|This resource (this order, this account)|Handler (`<M>.Application`)|Load it, then `authorization.CanAsync(user.Principal, resource, <Resource>Operations.<Op>)`|
|A list for owners|Handler|Sets the owner filter from `ICurrentUser` unless the caller sees every row|

- The rule: one `<Resource>AuthorizationHandler : AuthorizationHandler<OperationAuthorizationRequirement, <Resource>>` in `<M>.Application`, registered in `Install` as a scoped `IAuthorizationHandler`. Operations: static `<Resource>Operations` (`Read`, `Change`, …).
- Denied → the not-found error (404), never 403: existence does not leak.
- The Api assembly takes neither `IAuthorizationService` nor `ICurrentUser` (convention `EndpointsLeaveResourceChecksToHandlers`).

**Who the user is on every edge**
- `ICurrentUser.Principal` is what a handler authorizes. Over HTTP: a copy of the request principal plus `moderato:user-id` = `ICurrentUser.UserId`; the session cookie keeps only the mapped claims.
- In a message or job: the user ID only. Permissions never travel (until #221 decides otherwise): a stale or forged permission in a message must not grant. An owner rule answers as over HTTP; a permission rule denies.
- Owner match: `ClaimsPrincipal.FindUserId()` (`moderato:user-id`, then `NameIdentifier`, `sub`), ordinal compare.

**Package**
- `Moderato.Authorization` (host-neutral, only `Microsoft.AspNetCore.Authorization`): `CanAsync`, `HasPermission`, `FindUserId`, `ModeratoClaimTypes`. Part of `Moderato.Layer.Application`. `AddPermissions` stays in `Moderato.AspNetCore.Endpoints`.

## Rejected
|Alternative|Why|
|-|-|
|Resource check in the endpoint (filter, `OrderAccess`)|A message or job skips it: two answers for one use case|
|Policy with a resource in the endpoint (`IAuthorizationService` in Api)|Same: the edge decides; the handler is the one entry for every caller|
|Own authorization abstraction|Native `IAuthorizationService` + handlers do it; native first|
|Permissions in messages/jobs|Stale after a role change; forgeable by a producer; the owner rule needs only the ID|
|403 for another user's resource|Tells an attacker the ID exists|

## Consequences
- Skills: `api.md`, `platform.md`, `security`; package doc `Moderato.Authorization.md`; Banking snippets `get-account-handler`, `account-authorization-handler`.
- Convention test `EndpointsLeaveResourceChecksToHandlers()` in `Moderato.Testing.Architecture`; Ticketing and Banking run it.
- Ticketing: `OrderAuthorizationHandler`, `PaymentAuthorizationHandler`; `OrderCallers`, `OrderAccess` removed.
- A permission rule denies in a message or job; #221 decides whether a job may act with the user's permissions.
