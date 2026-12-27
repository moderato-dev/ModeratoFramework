# ADR-0068: Permissions do not travel; messages and jobs run as system work

Accepted · security · 2026-12-23

## Context
- A message or job carries the user id, not the permissions (ADR-0024). An owner rule ("my order") answers the same everywhere; a permission rule ("staff may read every order") says yes over HTTP and no in a message or job (#221).
- A job can run hours later, when the user has other rights or is gone.

## Decision
- The user's permissions are checked once: in the use case that accepts the request, before it sends the message or plans the job.
- Permissions are never put in a message and never loaded again for the user in a handler.
- The work behind it runs as system work: a named system actor with full rights within its tenant. The tenant filter always applies; managing tenants is not included (#317).
- The audit shows the system actor and which user triggered it.
- Rights per job or handler come later (#324).

## Rejected
|Alternative|Why|
|-|-|
|Load the user's permissions again in the handler|A lookup per message; a job fails halfway because someone changed role|
|Put the permissions in the message|Out of date after a change; the transport would have to be trusted|

## Consequences
- A use case that sends a message or plans a job must check first; the review checklist asks for it.
- A bug in a handler can touch everything in its tenant until #324.
- `ICurrentUser` has no `UserId` in a message or job: `SystemActor` and `TriggeredByUserId` instead (`Moderato.Context`). Other work without a user calls `CurrentUserAccessor.RunAsSystem`.
- A resource check passes a system actor only with the principal of its own scope; `HasPermission` says yes except for `tenants.*`, and `ITenantCreator.CreateAsync` refuses it.
