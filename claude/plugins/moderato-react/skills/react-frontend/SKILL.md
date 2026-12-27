---
name: react-frontend
description: Applies Moderato conventions to React and TypeScript frontends - the generated app and feature packages, shell, typed API layer, TanStack Query/Router/Form, forms and errors, UI contracts and the Tailwind adapter, i18n, accessibility. Use when writing, changing or reviewing frontend code in a Moderato solution.
paths:
  - "**/*.ts"
  - "**/*.tsx"
  - "**/package.json"
---

# Moderato frontend

pnpm workspaces · Turborepo · Vite · TypeScript strict · React 19 · TanStack Query/Router/Form. `dotnet new moderato-app` generates the workspace and `src/web/app`; `pnpm gen:feature --args <name> <Module>` generates a feature package (details: [architecture.md](references/architecture.md)). The packages are `@moderato-dev/*`; the proof is `src/web/playground`.

## Rules
1. Feature pages compose the components of `@moderato-dev/ui-contracts/components` (the app binds them to an adapter in `vite.config.ts`): no HTML elements, class names, inline styles, stylesheets, styling or component libraries (lint `moderato/no-ui-plumbing`). UI adapters hold no business logic: no query, API, shell or feature imports (lint `no-restricted-imports`). Every failing action shows its server error: `mutate` + `<FormProblem error={x.error} />` (lint `moderato/shown-mutation-error`).
2. Features never import each other; they import `ui-contracts` (or the contract package of a UI module, `ui-<topic>-contracts`), `shell`, `api`, `i18n` (lint `moderato/feature-boundaries`). Public surface = `src/index.ts`. Only tests and stories may import an adapter.
3. The API client is generated from the host's OpenAPI document of each module into one package, `src/web/api` (`pnpm api:generate`, orval), never hand-written; its build fails on drift (`pnpm api:check`). Import by module: `import { getOrderQuery, cancelOrderMutation, type OrderResponse } from '@<app>/api/<module>'`; do not read the folder: the typecheck tells you the signature.
4. Server data only through the generated options: `useQuery(getOrderQuery(id))`, `useApiMutation(cancelOrderMutation(id), { invalidates: [getOrderQuery(id).queryKey] })`; one query-key scope per module (`<module>Queries.all()`).
5. Backend decides; client validation is UX only.
6. Every text translated (ICU, typed keys): `@moderato-dev/i18n`, skill `localization`.
7. WCAG 2.2 AA; design tokens only (no raw colours, sizes or utility classes in TSX).
8. Native HTML first (`dialog`, popover, `details`, native inputs); React Aria only where HTML has no equivalent (date picker, combobox, menu, tabs, table).
9. Style: Prettier (`printWidth` 100, `pnpm format`; CI runs `format:check`); lint `curly: all` and `max-lines` 150 (blank lines, comments, tests and generated files not counted: split the file) and one component per file (`moderato/one-component`). A component in blocks, a blank line between: hooks · derived values · handlers · return; a guard `if (…) { return; }` on its own lines. Comments: none by default; only a constraint, invariant or workaround (+ issue), ≤ 2 lines; TSDoc only on a package's exports, ≤ 5 lines.

## References
|Need|File|
|-|-|
|Packages, the generated app, feature layout, new-feature steps, routes|[architecture.md](references/architecture.md)|
|Shell: config, BFF contract, providers, errors, screen lock, testing helper|[shell.md](references/shell.md)|
|Settings screens of a tenant or platform admin: places, sections, origin, secret field|[settings-screens.md](references/settings-screens.md)|
|Admin area of a tenant or unit: one place for users, roles, settings, applications|[admin-area.md](references/admin-area.md)|
|Sign-in pages: `/account`, steps, own bundle|[sign-in-pages.md](references/sign-in-pages.md)|
|API layer, Query, URL state, performance|[state-and-data.md](references/state-and-data.md)|
|Forms, validation, errors|[forms-and-errors.md](references/forms-and-errors.md)|
|Choose a UI component: one line each, then open one page (props, events, behaviour, examples)|[components.md](references/components.md)|
|UI contracts, Tailwind adapter, tokens, a11y, i18n|[ui-and-styling.md](references/ui-and-styling.md)|
|Write a UI adapter (client design system)|[write-a-ui-adapter.md](references/write-a-ui-adapter.md)|
|Tests and stories|skill `frontend-testing`|
