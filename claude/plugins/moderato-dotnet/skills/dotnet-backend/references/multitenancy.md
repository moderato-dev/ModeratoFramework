# Multitenancy

- Tenant management is its own module: [Moderato.Modules.Tenants](../../packages/references/Moderato.Modules.Tenants.md) (create, rename, suspend at runtime; the app chooses what happens to an old slug). App code creates a tenant through `ITenantCreator`, never in the tables. Other domains (and the application layer) never see tenants.
- One organisation uses the app: `moderato-app --single-tenant`, modules with `moderato-module --single-tenant`; the rest of this page does not apply.
- Strategy per project; the framework implements the **tenant column**: `TenantId` = a time-ordered GUID that never changes: the only key in tables, headers, messages and jobs. `TenantSlug` = the readable name (`acme`, DNS label) for people, URLs and logs; never store it as the key, a rename would touch every row (ADR-0064). Tenants (id, slug, name) come from `ITenantCatalog` (`Moderato:MultiTenancy:Tenants` in configuration, or the tenant module's database: `--tenant-catalog`). Opt-in: `<ModeratoMultiTenancy>true</ModeratoMultiTenancy>` in `Directory.Build.props` (the app template sets it, `false` with `--single-tenant`) adds the multitenancy packages next to the layer packages; `TenantId` (`Moderato.MultiTenancy.Primitives`) may travel in `Domain.Shared`, contracts and messages (ADR-0042).
- Request: the app chooses its tenant resolvers in code, one or more, no default: path, subdomain, header, session choice, claim or its own ([table](../../packages/references/Moderato.MultiTenancy.AspNetCore.md#choose-the-resolvers)). They fill the scoped `ITenantContext`. Signed in without a tenant → 403 `tenancy.tenant-required`; unknown tenant or not the user's → 404 `tenancy.tenant-unknown`; two that disagree → 400 `tenancy.tenant-conflict`; suspended → 403 `tenancy.tenant-suspended`. Never read a tenant from the URL, a header or a body in app code.
- Links: `LinkGenerator` inside a request, `TenantLinks.PathOf(slug, path)` in a mail or a job; never write `/t/acme` yourself.
- Database: every tenant-owned row type calls `IsTenantOwned()` (`TenantId` column, query filter, save guard); the DbContext implements `ITenantIsolatedDbContext` and is registered with `.UseTenantIsolation()`. Fail-closed: a query on tenant-owned rows in host scope throws; `IgnoreQueryFilters()` is refused. Another tenant's row simply does not exist → 404.
- Host-scope maintenance only: `using (db.TenantIsolation.BypassForHostMaintenance("reason"))` (greppable, reason required, not nested). Prefer a scope per tenant (`TenantContextAccessor.Set`). Raw SQL is not filtered: add the tenant predicate yourself.
- Files: a folder per tenant in shared containers, own containers for a tenant with its own database; the framework builds the path and refuses another tenant's ([Moderato.Files](../../packages/references/Moderato.Files.md), ADR-0059).
- Not tenant-isolated on purpose: the audit module (own nullable tenant column: host work has none; it checks the tenant on write and filters on read), outbox and inbox rows (relay runs in host scope), idempotency records (scoped by tenant in their key).
- Parts of an organisation with their own data (workspaces, branches): [units.md](units.md), next to the tenant filter.
- Suspended tenant (`TenantInfo.IsSuspended`): sessions and tokens are refused, sign-in shows a message page, jobs and outgoing messages wait without losing an attempt. The framework does this; do not check it in app code. A webhook gets `false` from `TrySelectAsync`.

|Crossing|Tenant handling|
|-|-|
|HTTP|The tenant resolvers of the app|
|Domain events|None (same module, same tenant)|
|Integration events|`tenant-id` header in the envelope, restored in the subscriber's scope|
|Background jobs|Captured on schedule, restored on execute; `RecurringScope.PerTenant` runs once per catalog tenant|
|Cross-tenant administration|`RequirePlatformUser()` + a permission: a user of a tenant gets 403. List, chooser, switcher and the users of one tenant: [Moderato.Modules.Tenants](../../packages/references/Moderato.Modules.Tenants.md#screens)|
|Signed in without a tenant|A platform user has an app-wide role and no tenant data; anyone else has no permission and gets the shell's no-tenant page|
|Webhooks|`SkipTenantResolution()` + `TenantSelection.TrySelectAsync(payload tenant)`, then `RunAsSystem(SystemActors.Integration("github"))` ([Moderato.Context](../../packages/references/Moderato.Context.md))|
|System actor|Everything within its tenant, nothing in another; no tenant management (ADR-0068)|

Logs: every line of a request, message or job in a tenant carries `TenantId` and `TenantSlug` (log scope); do not add them by hand.

Exception: tenant management and cross-tenant administration: there the tenant is the domain. Tests: `api.Teller(tenant)`, `api.InTenantAsync(tenant, …)`; each tenant scenario asserts 404 for another tenant's data.

## Sign-up
The sign-up is the app's own process: its form, checks, verification, mail. The framework gives the blocks (example: `samples/Ticketing/src/Ticketing.Host/SigningUp/`):

|Step|Block|
|-|-|
|Create the tenant and everything in it, all or nothing|`ITenantCreator.CreateAsync(newTenant, toError, setUp, ct)`|
|In `setUp`: the first admin|`ITenantAdmins.NameFirstAsync(email, ct)`: the first verified sign-in through the identity provider becomes tenant admin|
|Not yet (#165): a first admin with a password|A user made with `UserManager.CreateAsync(user, password)` + `ITenantAdmins.AddAsync` cannot sign in: local sign-in does not work with `AddModeratoIdentity`, and its session has no tenant. Use `NameFirstAsync`|
|In `setUp`: the app's first data|The module's own handlers from `services`|
|After it|Mail, calls to other systems, then `/bff/login?tenant=<id>`|

- The endpoint is anonymous: `.AllowAnonymous().SkipTenantResolution().RequireRateLimiting(ModeratoPolicies.StrictRateLimit)`; the app decides who may sign up.
- Modules that take part have the same connection string as the tenant module.
- A tenant always keeps a tenant admin ([rules](../../packages/references/Moderato.Modules.Identity.md#manage-roles-in-the-app)).
