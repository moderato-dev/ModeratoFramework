# ADR-0040: UI contract binding: build time by default, one shareable binding module for micro frontends

Accepted · frontend · 2026-12-17

## In short
- **Decided:** bind the contract components to the app's adapter **at build time**: features import them from a new subpath `@moderato-dev/ui-contracts/components`, which an own small Vite plugin (`@moderato-dev/ui-contracts/vite`; standard `resolveId`/`load` hooks, no new package) redirects to a generated module; overrides and custom components in its config; the runtime registry goes.
- **Theming stays runtime:** design tokens are CSS custom properties (ADR-0027), so a reusable module (#21) takes the app's look from the app's tokens and adapter, in every option.
- **Micro frontends later:** the binding is one module specifier; a separately built frontend marks every package that holds a React context or the binding as a shared singleton (import map or Module Federation), so it renders with the host's adapter and contexts: `react`, `react-dom`, `@moderato-dev/ui-contracts` (incl. the binding subpath and the app's adapter it resolves to), `@moderato-dev/shell`, `@moderato-dev/i18n` (with `i18next`, `react-i18next`), `@tanstack/react-query`, `@tanstack/react-router`. No federation dependency until an app needs it.
- Why: ≈ 296 → ≈ 161 kB gzip at startup (#40, measured), unused components not shipped, a small own plugin (estimate ≈ 50 lines); neither micro frontends nor reusable modules need a runtime registry.

## Context
- Today features import contract components (`Button`, …) from `@moderato-dev/ui-contracts`, whose `package.json` has only a `.` export (types, contract wrappers, `UiProvider`); each looks up the implementation in React context (`UiProvider components={tailwindComponents}`), so the whole adapter is in the startup bundle (`useContractComponent`, `src/web/packages/ui-contracts/src/provider.tsx`).
- Owner, 2026-12-15: build-time binding accepted (own small Vite plugin, overrides in its config, runtime registry removed, per-component lazy only for heavy on-demand components). Owner, 2026-12-16: compare the options first, with **micro frontends** and **predefined reusable modules that must follow the application's styles** in mind.
- Criteria: (a) micro frontends: frontends of modules built and deployed independently; (b) reusable framework modules shipping a frontend (`@moderato-dev/module-<x>`, #21) that look like each app; (c) startup bundle size: runtime registry ≈ 296 kB gzip, build-time ≈ 161 kB (playground, #40); (d) maintenance and dependencies (ADR-0006).
- Facts checked 2026-12-16: Vite 8 (March 2026) bundles with Rolldown, which keeps the Rollup/Vite plugin API ("most existing Vite plugins work out of the box"). `@module-federation/vite` 1.26.1 (15 Dec 2026, MIT) supports Vite 5–8 and adds 11 packages to a Vite install (runtime, SDK, DTS plugin, `ws`, `undici`, `adm-zip`). `@originjs/vite-plugin-federation` last released April 2025. Native Federation (`@softarc/native-federation` 4.13, import maps + ES modules, bundler-agnostic) adds 7 direct dependencies (incl. `typescript`, `chalk`). Import maps are Baseline widely available; several import maps per page only in Chrome 133+ and Safari 18.4+.
- Federation shares modules whole: a shared module is not tree-shaken, because the host cannot know what remotes use (shared tree-shaking is an experimental opt-in in Rspack only, not in the Vite plugin).
- React contexts in `src/web` today: `UiProvider` (`@moderato-dev/ui-contracts`), `ShellContext`, `AuthContext`, `LayoutContext` (`@moderato-dev/shell`), `FormIdContext` (`@moderato-dev/ui-tailwind`), `I18nextProvider` (`@moderato-dev/i18n` via `react-i18next`); `@moderato-dev/shell` also relies on the TanStack Query and Router contexts. A context only works across frontends if the package that creates it is loaded once.

## Options
|#|Option|How|
|-|-|-|
|A|Runtime registry, eager (today)|Adapter object in React context; contract components look up by name|
|B|Runtime registry, lazy entries|As A, entries are `React.lazy(() => import(...))`|
|C|Build-time binding, own Vite plugin|`@moderato-dev/ui-contracts/components` resolves to a generated module that re-exports the adapter's implementations, overrides from the plugin config replace single ones|
|D|Build-time binding, plain `resolve.alias`|App aliases `@moderato-dev/ui-contracts/components` to its own `ui.ts` (`export * from '@moderato-dev/ui-tailwind'` + overrides), checked with `satisfies`|
|E|Module Federation (`@module-federation/vite`)|Remotes loaded at runtime; the singleton list (In short) shared|
|F|Native Federation / plain import maps|ES modules + an import map maps shared specifiers to one URL|
|G|Design tokens as CSS custom properties|Theming at runtime; orthogonal: combines with every option|
|H|Web components as contracts|Custom elements, adapter-agnostic DOM|

## Matrix
|#|(a) Micro frontends|(b) Reusable modules follow app styles|(c) Startup (gzip)|(d) Maintenance, dependencies|
|-|-|-|-|-|
|A|Works if `react` + `ui-contracts` are shared singletons (context identity); remote gets the host adapter|Yes: module renders whatever the app provided|≈ 296 kB: every component|Exists; no dependency|
|B|As A|Yes|Between: every lazy entry is a chunk + a Suspense boundary; waterfalls on first render of a page|Lazy wrappers per entry, Suspense fallbacks to design; no dependency|
|C|Remote built alone binds to its own adapter copy, unless the binding specifier is shared/external, then it uses the host's (same rule as A)|Yes: module packages import contracts by bare specifier; the app's build binds them to the app's adapter + overrides; tokens give the colours|≈ 161 kB: only used components, with the page that uses them|Estimated ≈ 50 lines + tests in `ui-contracts`, standard hooks stable since Rollup; no dependency. The generated module is virtual, so `tsc` does not see it: a typed declaration for the subpath is needed|
|D|As C|As C|As C|No plugin code; each app keeps a hand-written `ui.ts`; no generated check that a contract is missing beyond TypeScript|
|E|Built for it: independent deploys, version negotiation of shared modules|Yes if the binding module is shared; shared adapter loads whole|Shared singletons load eagerly and are not tree-shaken (experimental opt-in in Rspack only): ≈ A for the adapter, plus the federation runtime|11 packages, own runtime, Vite-version coupling; only worth it with real micro frontends|
|F|Works: one URL per shared specifier; remotes known at build/start|As E|As E, without a federation runtime; more requests without bundling|Import map generation is small; Native Federation adds 7 deps; several maps per page not Baseline|
|G|Host tokens apply to remote DOM in the same document|This is how styles follow the app; a tenant theme swaps one stylesheet|~0|`theme.css` exists (ADR-0027)|
|H|Framework-agnostic remotes|CSS variables pierce shadow DOM; other styles do not|Similar to C|Rewrite of the adapter; React Aria is React-only; rejected|

## Decision
- Owner, 2026-12-17 (accepted): module packages ship pre-built ESM that imports contract components only; the app picks the adapter plus overrides; the app's build only resolves the binding and compiles just its own modules and customisations.
- **C:** `@moderato-dev/ui-contracts` gets two subpath exports next to `.`: `./components` (what features and module packages import components from; its shipped `.d.ts` declares every contract component with its contract props, so `tsc` type-checks imports without seeing the generated module) and `./vite` (the plugin). `moderatoUi({ adapter: '@moderato-dev/ui-tailwind', overrides: { Button: './src/ui/Button.tsx' } })` redirects `@moderato-dev/ui-contracts/components` to a generated virtual module that re-exports the adapter's implementations and the overrides; the plugin checks at build that every contract has an implementation, and overrides are checked with `satisfies` against the contract props. `.` keeps the types and `UiProvider` with `navigate` and messages only. Vitest uses the same Vite config. (Future: `ui-tailwind`'s Storybook renders through `UiProvider` today and would switch to the plugin.)
- **Lazy per component** only for heavy components shown on demand (`lazy: ['DateField']` in the plugin config).
- **Reusable modules (#21)** ship ESM that imports contract components by bare specifier (never a bundled adapter) and no colours or sizes outside tokens; the app's build binds them.
- **Micro frontends:** when an app needs them, these are shared singletons: `react`, `react-dom`, `@moderato-dev/ui-contracts` (incl. the binding subpath and the app's adapter it resolves to), `@moderato-dev/shell`, `@moderato-dev/i18n` (with `i18next`, `react-i18next`), `@tanstack/react-query`, `@tanstack/react-router`; through an import map (F) by default, Module Federation (E) only when version negotiation between independently deployed remotes is needed. A spike issue decides it then; until then the `react-frontend` skill keeps "feature packages, keep switching easy".
- **Routes (#41):** code-based routes with `lazyPage` (shell; `lazyRouteComponent` until ADR-0046's amendment) per page (no file-based routes, so no TanStack `autoCodeSplitting`); a module package exports its routes (`routes.ts`) and the app composes them.
- **Theming:** tokens (G) stay the only runtime theming layer; no runtime adapter swap.
- Amendment (#292, owner 2026-12-21): component folders by **family**, no atomic levels: `ui-contracts` and every adapter group components in `actions/`, `fields/`, `form/`, `overlays/`, `navigation/`, `data/`, `feedback/`, `layout/`, one folder per component (#283). Why: a family follows what a component does, so its place is obvious; atoms/molecules/organisms invite debates about a component's level. Tests in both packages fail on a component outside a family folder.
- Amendment (#338, #412, owner 2026-12-23): the binding covers more than one contract package. UI modules (ADR-0060) extend the base contracts to one set; the plugin config combines implementations and replaces single ones on purpose:
  `moderatoUi({ combine: ['@moderato-dev/ui-tailwind', '@moderato-dev/ui-map-leaflet'], replace: { Button: './src/ui/Button.tsx' } })` (this replaces `adapter` + `overrides`). The same name in two combined sets is an error. A required contract without an implementation: in development only that component shows the error, the type check and the release build stop.
- Built (#412, 2026-12-23):
  - A contract package has `"moderato": { "uiContracts": true }` in its `package.json`; its `./components` exports are the contracts. The plugin finds them through the dependencies of the app and its modules.
  - The type check is a written, committed file, `src/ui.gen.ts`; a release build with an outdated one rewrites it and stops. An app's `build` runs `vite build && tsc`: with `tsc` first, an outdated file would fail before Vite can rewrite it.
  - Components sit in `ui-*.js` chunks per group of pages, so a page chunk stays page code; `ui-tailwind` builds one file per component.
  - Measured (gzip, first load): playground 309.6 → 174.0 kB; Ticketing 178.0 kB after. Budget of the first load 320 → 200 kB.

## Rejected
|Alternative|Why|
|-|-|
|A Runtime registry, eager|≈ 135 kB gzip more at startup for a swap nobody needs at runtime; tokens cover theming|
|B Lazy registry entries|Suspense waterfalls and fallbacks per component; build-time binding gets the same split for free with the page chunk|
|D Plain alias|Viable fallback, but every app hand-maintains the binding file; the plugin generates it and reports a missing implementation at build|
|E/F now|Dependencies and an eager, untree-shaken shared adapter for a need no app has yet|
|H Web components|Rewrite; React Aria, focus management and forms are React-only|

## Consequences
- Startup ≈ 161 kB gzip; the playground's `index-*.js` budget can drop accordingly.
- Prebundling in dev (`optimizeDeps`) must not inline contracts into module packages: verify in the implementation (exclude `@moderato-dev/*` from prebundling if needed).
- A separately built frontend that does not share the binding module shows its own adapter (host tokens still apply): the micro-frontend rule above must be followed.
- Trade-off of C: the generated virtual module is not type-checked by `tsc`; the typed `./components` declaration is the contract, and the plugin's build check catches a missing implementation.
- `react-frontend` `architecture.md` ("Real micro-frontends → Module Federation") changes to this ADR's rule: import map by default, Module Federation only for version negotiation.
- Feeds the "UI contracts and adapters" ADR of the ADR-0027 split (#38); `react-frontend` skill (`ui-and-styling.md`, `architecture.md`) changes with the implementation.
