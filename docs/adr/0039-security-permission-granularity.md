# ADR-0039: Permission granularity: the module decides, framework modules go fine-grained

Accepted · security · 2026-12-16

Extended by ADR-0068 (#221): permissions do not travel; messages and jobs run as system work

## In short
- The framework supports **any granularity**: a permission is a string and an authorization policy (`AddPermissions`, `RequireAuthorization`); nothing assumes one per use case or one per area.
- **Reusable framework modules** (audit, identity, #21 modules) define **fine-grained** permissions, one per use case or action, so each app maps them onto its own roles.
- **App modules choose.** The feature template keeps generating one permission per use case; a module that never needs to split them points the endpoint at an existing area permission (`catalog.halls.manage`) and deletes the generated constant.
- Roles → permissions through the **role providers** (Code, Configuration, Database; #83), never in a module: a module ships permissions, the app owns roles.
- Names: `<module>.<area>.<action>`, lowercase kebab-case segments, the module prefix = `<Module>Names.Module` in kebab-case; a permission string is stable once shipped.
- Why: granularity is a business choice per app (owner, 2026-12-16); only a module used by several apps cannot know their roles, so it must not bundle use cases.

## Context
- #71 asked: coarse per area (`catalog.halls.manage`) or one per use case, as the feature template generates (`<module>.<area>.<feature>`)?
- Owner, 2026-12-15: permissions per use case, defined in code per module with display-name keys, grouped in *permission categories* (like Azure DevOps PAT scopes), optional *permission levels* only where permissions depend on each other (presets; storage stays explicit permissions, no implicit inheritance). Roles and role→permission links in the database through the identity module (#83).
- Owner, 2026-12-16: "This is for the app or modules to decide how fine grained they want to go. And it depends. For our modules: I would go quite fine grained, as different applications could use them and configure roles for them."
- Today: Banking (snippets) is per action (`banking.accounts.open`, `banking.accounts.read-own`, `banking.accounts.manage`); Ticketing is mostly coarse per area (`catalog.halls.manage`, `catalog.read`), with a few per action (`reservations.orders.place`, `payments.refund`); `Moderato.Modules.Audit` declares two per audited module (`<module>.audit.read-changes`, `<module>.audit.read-views`) and `identity.audit.read-security` (#315); the feature template generates `<module>.<area>.<action>` per use case (#112).
- A role can always combine fine permissions; a coarse permission can never be split for one app without changing the module.

## Decision
**Granularity**
|Module kind|Rule|
|-|-|
|Framework module (shipped as a package, used by several apps)|One permission per use case or action (read, read-own, create, change, delete, approve, …). Never one permission for unrelated use cases. Group them in permission categories; add permission levels only where one permission is useless without another|
|App module|Its own choice. Default: the feature template's one permission per use case. Coarser (one per area, e.g. `manage` + `read`) when the app's roles never split them|
|Composite rules|A policy in `<M>.Api` (`BankingPolicies`) or `RequireAnyPermission(a, b)`; not a new permission that means "a or b"|

- Coarsening an app module: point the generated endpoint's `RequireAuthorization` at the existing permission and delete the generated `<UseCase>Permissions` class (and its line in `All`).
- Splitting a permission later: the module adds the new permissions and declares the split in code ("`x.y.create` and `x.y.change` were split from `x.y.manage`"); it never writes role tables, because those belong to the identity module. The identity module (#83) owns applying it: it grants the new permissions to every role that had the old one (database provider), once per split, so nobody loses access. Code and Configuration providers are edited by the app. New functionality is never granted automatically; release notes tell tenant admins (decided 2026-12-15).

**Roles → permissions: role providers (#83, ADR-0036)**
|Provider|Roles and their permissions from|Fits|
|-|-|-|
|Code|Constants in the app (`IRoleProvider`), seeded system roles|Apps with fixed roles|
|Configuration|`appsettings` (ADR-0026's `Moderato:Bff:RolePermissions` becomes this provider)|Simple apps, today's template|
|Database|Identity module tables (`IEditableRoleProvider` for non-system roles)|Multi-tenant apps with tenant-defined roles|

- The roles themselves come from the one role source (ADR-0036); the provider only maps role → permissions. Unmapped roles grant nothing.
- Amendment (#537): a role in code is one class (`IStaticRole`, `AddRole<TRole>()`) in the host that signs users in. Code holds only the roles the app cannot do without; all others are data (`AllowOwnRoles`). Not a project of its own and not in a module: only that host turns roles into permissions, other services see permissions.
- The providers map roles for the BFF cookie session, where every sign-in scheme ends (ADR-0036). `JwtBearer` (clients hosted elsewhere) gets no mapping: its policies check the `permission` claim, so the token must carry it, or the app adds a claims transformation that calls the same provider (`platform.md`, Authorization).
- A framework module ships permissions (and categories/levels), never roles: the app decides which role gets which permission.

**Names**
- `<module>.<area>.<action>`: lowercase kebab-case segments; `<module>` = `<Module>Names.Module` in kebab-case (`hrModule` → `hr-module`; also the route prefix); `<area>` = the resource (plural, as in the route); `<action>` = the use case or verb without the area noun (`open`, `read`, `read-own`, `manage`, `create`): `catalog.halls.create`, not `catalog.halls.create-hall`.
- A module-wide permission may drop the area (`catalog.read`).
- Flat constants in `<M>.Application.Contracts` plus `All`; the string is the policy name and the `permission` claim value. Once shipped it is stored in role→permission links: renaming is a breaking change with a migration.
- Display names: a localization key per permission and per category (#83).

## Rejected
|Alternative|Why|
|-|-|
|Framework-wide rule: always coarse per area|Reusable modules could not be mapped onto different apps' roles|
|Framework-wide rule: always one per use case|Apps with a few fixed roles get long role lists for no gain; the owner leaves it to the app|
|Implicit inheritance (`manage` implies `read`)|Hidden grants; levels are presets that write explicit permissions|
|Modules ship roles|Roles are the app's; the same module serves apps with different roles|
|Change the feature template to a coarse default|A coarse permission cannot be split without changing the module; per use case is the safe default and coarsening is one edit|

## Consequences
- Feature template derives the action (#112). Skills (`api.md`, `platform.md`, `security`) state the rule and the name format.
- Ticketing's coarse permissions are a valid app choice; Banking stays per action.
- Framework modules built from now on (#83 identity, #21) define per-use-case permissions with categories and display keys.
- The feature template drops the area noun from the use-case name (`CreateHall` in area `Halls` generates `catalog.halls.create`; #112).
- To build: a convention test (via `Moderato.Testing.Architecture`) that every permission in `All` starts with the module name and has kebab-case segments.
