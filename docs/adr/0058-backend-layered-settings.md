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
- Own small `Moderato.Settings` on native blocks (options, `HybridCache`, audit, outbox). One `SettingValue` table with layer and scope.
- Every change is audited: layer, old and new value (#323). A message through the outbox evicts the cache on every instance.

**Secrets**
- A secret setting stores a reference only. The value is resolved from the secret store when read; never returned by an API, never logged; the UI can set or replace it, not read it.
- One secret store port with adapters: Azure Key Vault, HashiCorp Vault/OpenBao, AWS Secrets Manager, and the database encrypted with ASP.NET Core Data Protection. Built first: Key Vault and the database (#364).
- The database adapter is a real option (on-premises without a vault), safe only when the key ring lives outside the database and is protected by a certificate or DPAPI; it refuses an unprotected key ring.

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
|Secret values in the settings table|One leak of the table leaks every secret|

## Consequences
- #363 builds the core, #364 the secret store, #365 the screens.
- To settle in #363, test first: options are read synchronously and the store is asynchronous, so values must be loaded before the first read; `IOptionsMonitor<T>` caches per name, not per tenant.
- An admin screen that tightens bounds needs a count of affected tenants before saving.
- A higher number of layers makes "why this value" harder to see: the UI shows the origin layer of each value (#365).
