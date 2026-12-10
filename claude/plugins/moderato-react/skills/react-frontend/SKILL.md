---
name: react-frontend
description: Applies Moderato conventions to React and TypeScript frontends - monorepo packages, features, business vs UI components, shell, TanStack Query/Router/Form, styling adapters, design tokens, accessibility. Use when writing, changing or reviewing frontend code in a Moderato solution.
paths:
  - "**/*.ts"
  - "**/*.tsx"
  - "**/package.json"
---

# Moderato frontend

pnpm workspaces · Turborepo · Vite · TypeScript strict · TanStack Query/Router/Table/Form. New features via `turbo gen`.

## Rules
1. Business components: no HTML/CSS/UI plumbing. UI components: no business logic.
2. Features never import each other; only `ui-contracts`, shell, shared utils (lint rule). Public surface = `index.ts`.
3. API types generated from OpenAPI; never hand-written.
4. Server data only via feature hooks on a typed query key factory (`queryOptions`).
5. Backend decides; form validation is UX only.
6. Every text translated (ICU, typed keys) — see `localization` skill.
7. WCAG 2.2 AA in UI components; design tokens only (no raw colours/spacing).

## References
|Need|File|
|-|-|
|Packages, feature layout, micro-frontends|[architecture.md](references/architecture.md)|
|Shell building blocks|[shell.md](references/shell.md)|
|State, Query, URL state, performance|[state-and-data.md](references/state-and-data.md)|
|Forms, validation, errors|[forms-and-errors.md](references/forms-and-errors.md)|
|UI contracts, adapters, styling, tokens, a11y|[ui-and-styling.md](references/ui-and-styling.md)|
