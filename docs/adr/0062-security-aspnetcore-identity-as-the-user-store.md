# ADR-0062: ASP.NET Core Identity is the user store for every sign-in scheme

Accepted · security · 2026-12-23

## Context
- ADR-0036 kept ASP.NET Core Identity for local accounts only and planned an own app user store. Today that store is in memory: users are gone after a restart (#229, #123).
- Tenant membership, audit, blocking and personal keys need a stored user, also when Entra manages everything.
- Lockout, password reset, external logins and tokens exist in ASP.NET Core Identity and are proven; identity is hard to get right.

## Decision
**One store**
- ASP.NET Core Identity stores the app users of every scheme (`oidc`, `windows`, `local`) in the identity module's schema. One record per app user; its id is the app user id.
- A sign-in through a provider is a `UserLoginInfo` (provider = scheme + issuer, key = subject). Email alone never links a login, unless the app chooses that for a provider (amended 2026-12-26, #231: ADR-0036).
- The client app chooses the user scope in code, no default:

|Scope|One person in two tenants|Fits|Built|
|-|-|-|-|
|Per tenant|Two app users, own profile and roles each; user names, logins and merging stay within a tenant|Business SaaS|First|
|Across tenants|One app user with a membership and roles per tenant|One profile everywhere, such as a parent with children in several schools|Designed, later|

- Merging two users stays within a tenant; there is no merge over tenants (amended 2026-12-26, #231).
- Tables, events and sessions carry user and tenant apart, so the second scope fits without a new design. A running app that switches needs a data migration.
- Works without the tenant module: no tenant column and no scope to choose.

**Joining a tenant, and the platform**
- Roles always belong to a user *in a tenant* (or in a unit, ADR-0061), in both scopes. Joining a tenant = a membership there; every role marked as default is assigned automatically at that moment. With users per tenant that is the sign-up. They are stored as normal roles: visible on the user's detail page and removable.
- A tenant admin can create default roles too, for the own tenant. A role that becomes default is also assigned to the existing users of that tenant, after a confirmation that shows how many. Making it not default takes it away from nobody.
- Amendment (#270): the first admin is a user the app adds, or an e-mail address named when the tenant is created; the first sign-in with that verified address gets the role. A tenant keeps at least one enabled admin. When the identity provider names no tenant, the stored users decide who is a member; an open sign-in policy never does.
- With one user across tenants only the profile is shared; all other data stays inside its tenant.
- Multi-tenant app: the platform is not a tenant and there is no "admin tenant". Platform users are their own users with platform roles; a person active in both has two users. The client app chooses whether both use the same sign-in or an own one.
- App without tenants: one pool of users; the platform admin is a user with an app-wide role.
- A platform role manages tenants, their users and settings. Looking at a tenant's data is closed; the client app decides whether to open it by adding support access (#245), an opt-in feature (ADR-0063).

**One role source per app (confirms ADR-0036)**
- Roles come from one place: the identity provider or the app. `IRoleSource` is the seam: claims → roles is an implementation of it (`ClaimsRoleSource`), roles managed in the app another (`DatabaseRoleSource`). An app that needs something else writes its own.
- Roles become permissions through the role providers (ADR-0039), whatever the source.
- Roles from another source are read-only in the app; the user's detail page shows them with the time of the last sign-in and of the last role sync.

**Two modes, chosen in code**
|Mode|Users and roles|In the app|
|-|-|-|
|Managed by the identity provider|In Entra or another OpenID provider; claims map to static roles in code|A minimal stored user (id, logins, name), created at first sign-in; no management screens, unless the app adds them with `ManageUsers()` (#441): see users and why they have a right, block them; profile and roles read-only|
|Managed by the app|In the identity module|Management module with API and screens|

**How someone signed in** is kept with the session: scheme, method (such as MFA) and time, so that a role, permission, part of the app or action can ask for a stronger or more recent sign-in. The rules: sign-in requirements (ADR-0047).

**Events** through the outbox (ADR-0019), names and payloads as in ADR-0036: `AppUserCreated`, `LoginAdded`, `LoginRemoved`, `AppUsersMerged`, `AppUserRolesChanged`.

## Rejected
|Alternative|Why|
|-|-|
|Own app user store next to Identity|Two user records for one person; rebuilds what Identity has|
|Claims and database roles together|Unclear who is in charge of a role; an own `IRoleSource` covers the exception|
|No stored user when Entra manages everything|Membership, audit and blocking need a record|

## Consequences
- Replaces in ADR-0036: the rejection of ASP.NET Core Identity as the store for every scheme, and app users that are always shared over tenants (now the app's choice). Its schemes, sign-in policies, role source, role map and events stay.
- An app with only Entra also gets Identity's tables, with empty password columns; the password features themselves are separate packages (#239).
- When roles come from claims, a role is taken away in the provider and works from the next refresh; blocking the user in the app works sooner.
- The tables of the preview (local accounts, no tenant) need a migration.
- Build: store and logins, then events and the provider-managed mode, then Ticketing.
