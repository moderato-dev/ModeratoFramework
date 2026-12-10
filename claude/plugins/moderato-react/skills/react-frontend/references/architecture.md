# Frontend architecture

## Packages (one app per repo)
|Package|Role|
|-|-|
|`ui-contracts`|Component props/events, no styling|
|`ui-tailwind` / `ui-<client>`|Adapter implementing the contracts (BEM, CSS modules, tokens); chosen by the app|
|`shell`|Providers, auth, errors, unsaved-changes guard, auto logout; no routes|
|`features-*`|Reusable functional modules; export route definitions, don't mount them|
|`apps/<app>`|Thin app: picks adapter, sets up shell, composes routes|

Reusable packages come from `@moderato/*`.

## Feature layout
```
features-customers/
  api/         generated client, query keys, queryOptions, hooks
  components/  business components
  hooks/  routes/  types/
  index.ts     public surface
```

## Micro-frontends
- Real micro-frontends → Module Federation; until then feature packages, keep switching easy.
- Keep typing; mind versioning; React only.
- Backend URL per feature via the shell (mechanism open).
