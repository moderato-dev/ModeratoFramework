# ADR-0058: Layered settings: features and values in one system, secrets by reference, editions modelled

Accepted · backend · 2026-12-23

## Context
- Sessions, notification defaults and MCP allow-lists need values an admin can change per tenant, without a deploy (#362). Today every option comes from `appsettings`: one value for the whole installation.
- A tenant configures itself within what the platform and its plan allow; it must not weaken a security policy.
- Research (#228): no library has layers with locks and bounds. ABP is first value wins, `Microsoft.FeatureManagement` has filters instead of layers, Azure App Configuration is an operations store, not a tenant screen.

## Decision
**Layers**
- Order, weak to strong as a *default*: code → configuration (`appsettings`, environment) → platform → plan → tenant → unit → user. A lower layer (further to the right) overrides the default of the higher one.
- Example: `appsettings` 60, platform admin 30 → 30. Configuration is only a starting default; it cannot pin a value.
- Platform = the platform admin of the installation. It also exists without tenants; the layers are then code → configuration → platform.
- Each setting declares its type, default and the layers that may set it. Built first: code, platform, tenant. Plan, unit and user are modelled only.
- Code decides what exists: a feature the app did not add has no definition and cannot be switched on. An unknown key is an error.

**Features are settings**
- One system: a feature is an on/off setting; other settings hold numbers, text, choices or lists. All have a default and the same layers.

**Bounds and locks**
- A higher layer can lock a value or set bounds (range, allowed choices) for the layers below it. A lower layer may narrow bounds, never widen them.
- A tenant admin decides, the same way, whether users may override.
- A write outside the bounds or to a locked setting is refused.
- A locked setting is shown read-only with the reason ("Set by the platform"), not hidden.
- Tightened bounds correct the stored values that no longer fit:
  - Changed in the admin screen: on save the platform admin sees how many tenants are affected and picks *nearest allowed value* or *reset* (back to the inherited default); a job corrects the values, audited.
  - Changed in code: a data migration of the app corrects them at deploy; the app makes the same choice there.
  - *Nearest* exists for numbers only; lists and choices are reset.
  - Until a value is corrected, the value in use is already kept within the bounds.

**Use by modules**
- Modules read settings only through the native options pattern (`IOptionsSnapshot<T>`, `IOptionsMonitor<T>`), tenant-aware per request, and never reference the settings module.
- The settings module is optional: without it, values come from code and configuration; with it, it is an extra options source with the runtime layers.
- No generic settings endpoint: each module's API returns what its screens need.

**Storage**
- Own small `Moderato.Settings` on native blocks (options, audit, outbox). One `SettingValues` table with layer and scope.
- Every change is audited: layer, old and new value (#323). Every instance sees it within the refresh interval (Settled in #363).

**Settled in #363**
- Synchronous reads: every instance loads all stored values in memory before the host starts; a host that cannot load them does not start.
- Cache per tenant: the options name is the tenant ID, so the native per-name cache is per tenant; the default name is the platform.
- Other instances: a change raises a one-row revision in its own transaction; each instance polls it (5 s, configurable) and reloads. The instance that made the change reloads at once.
- Permission: one per module and layer, checked by the endpoint and again by the writer.
- Unknown key or wrong type in configuration: error at start. A stored value whose setting no longer exists: ignored and logged, so a rollback still starts.

**Settled in #429**
- A limit also holds for the layer that sets it: a layer that tightens a limit changes its own value in the same call.
- A lock does not touch the values of later layers: they are not used, and count again after unlocking.
- Range: numbers and durations. Choices: every type; for a list the allowed items. `null` never fits a limit.
- A change is checked against the newest revision; when another change came in between, it is checked again.
- Configuration outside a limit in code: error at start.

**Settled in #260**
- For a number the module can say that tenants only lower it: the platform's value is then the upper limit of every tenant, without a limit an admin has to set.

**Settled in #430**
- A platform change that leaves tenants with a value that no longer fits is refused until it names the correction. A change that keeps the limit (a lock) is not: the choice was made before.
- One path for both: the change, or the app's Migrator, stores a correction; a job of the settings module (every 5 minutes) does it. So a correction from code is audited too, shortly after the deploy instead of during it.
- A correction from code carries its limit: a host of the previous version may pick it up. It runs once per name.
- A correction the settings class refuses (a rule over more settings) is skipped and logged; the value in use stays within the limit.

**Secrets**
- A secret setting stores a reference only. The value is resolved from the secret store when read; never returned by an API, never logged; the UI can set or replace it, not read it.
- One secret store port with adapters: Azure Key Vault, HashiCorp Vault/OpenBao, AWS Secrets Manager, and the database encrypted with ASP.NET Core Data Protection. Built first: Key Vault and the database (#364).
- The database adapter is a real option (on-premises without a vault), safe only when the key ring lives outside the database and is protected by a certificate or DPAPI; it refuses an unprotected key ring.

**Settled in #364**
- The host chooses the store, no default; a host with a secret setting and no store does not start.
- Reading is asynchronous, so not part of the options: the options give the reference, `ISecretReader` the value.
- Name in the store = layer, tenant and key. A replaced secret keeps its name, so other instances read the new value at once; the reference gets a new version, so the change is audited.
- The store is called inside the database transaction, before the commit: when it fails or the request is cancelled, the settings roll back and the secrets already written get their previous value back. A new value without its audit record can remain only when the commit itself fails, the process stops in between, or the store also refuses the restore (logged as an error with the name).
- A secret in the configuration is a starting default like any other; the options then refer to its configuration key.
- The database adapter also refuses a key ring in a database and a leftover unprotected key.

**Settled in #365**
- Two places in the shell with one layout: `/settings` (tenant) and `/platform-settings`. An app without tenants uses only the second.
- Sections are built by hand in the module and listed in code by the app, like its navigation: no slots, no generated form.
- The API gives each setting its origin: app, platform or tenant, and who locked it. Code and configuration are one source for an admin.
- A section needs one permission, that of its endpoints. Without it the section is not listed and a direct link is refused.

**Editions: modelled only, built later (#366, #367)**
- Feature kinds: toggle, value/limit, quota (limit + usage counter + period), metered (pay as you go, fed by a usage meter).
- Edition = a bundle of feature values; it feeds the plan layer. Subscription = edition + add-ons + overrides for one tenant.
- Editions are data the platform admin manages, no code change. A hidden edition (such as non-profit) is not offered publicly; only the platform admin assigns it.

## Rejected
|Alternative|Why|
|-|-|
|ABP-style first value wins|No locks or bounds: a tenant could weaken a policy|
|`Microsoft.FeatureManagement` as the model|No layers, locks or bounds; a second vocabulary next to settings|
|Azure App Configuration as the store|Per environment, paid, no tenant screen|
|Configuration wins over, or can pin against, the admin screen|A value that cannot be changed in the screen, or an extra concept to explain|
|Leave values that no longer fit stored but ignored|Owner: a tightened limit corrects them|
|Hide locked settings|The tenant admin does not know why something behaves as it does|
|A message through the outbox to evict the cache (first plan)|A message reaches one instance (competing consumers), not each; a topic subscription per instance is infrastructure for one number|
|`HybridCache` for the values (first plan)|Asynchronous, and it does not invalidate the local cache of other instances|
|Secret values in the settings table|One leak of the table leaks every secret|
|A new name in the store for every change (#364)|Instances still holding the old reference find nothing until they refresh; the old values need a clean-up job|

## Consequences
- #363 builds the core, #364 the secret store, #365 the screens.
- All values are in memory on every instance: fine for settings, not a store for data that grows with use.
- An admin screen that tightens bounds needs a count of affected tenants before saving.
- A higher number of layers makes "why this value" harder to see: the screen shows the origin of each value (#365).
