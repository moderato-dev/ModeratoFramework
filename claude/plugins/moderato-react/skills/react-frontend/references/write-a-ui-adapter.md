# Write a UI adapter

An adapter = one package that implements every `@moderato-dev/ui-contracts` contract (e.g. a client design system). Features do not change. Reference: `src/web/packages/ui-tailwind`.

## 1. Implement the contracts
- One folder per component, in the contract's family folder (no atomic levels: [ui-and-styling.md](ui-and-styling.md), Folder rule): `src/<family>/<Name>/<Name>.tsx` + `<Name>.test.tsx`; styles per family (`src/<family>/<family>.module.css`) or per component.
- Export every component by its contract name; the app binds the package with `moderatoUi({ combine: ['@acme/ui-acme'] })`:
```ts
// src/index.ts
export { Button } from './actions/Button/Button.js';   // … every name in contractNames
```
- Build one file per component (`preserveModules`, `ui-tailwind/vite.config.ts`) and set `sideEffects` in `package.json`: an app then ships only what it uses.
- Props only from the contract; every text arrives translated; forward `testId` to `data-testid`; no business code (lint role `ui-adapter`).
- Every link to a page of the app: `href={hrefOf(to)}` and a plain click calls `navigate(to)` (both from `useUiEnvironment()`); a bare `to` loses the tenant in a new tab (#503).
- What everybody loads first (`AppFrame`, `Breadcrumb`, `ToastProvider`, `Link`) loads popovers, menus and the toast region with `lazy` (#497).
- `Button` takes the focus on the click, never on the mouse press (`preventDefault` on `mousedown`, `focus()` in `click`): leaving a field shows or clears its error, which moves the button and loses the click. Only for a pointer click (`event.detail > 0`): Enter in a field also clicks the submit button and must keep the focus in the field (#437).

## 2. Storybook: the contract stories, rendered by this adapter
The stories live next to the contracts in `ui-contracts`; the adapter only binds itself.
```ts
// .storybook/main.ts
import { contractStories } from '@moderato-dev/ui-contracts/storybook';
import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
const binding = moderatoUi({ combine: ['./src/index.ts'], typesFile: false });   // also in vitest.config.ts
export default {
  framework: '@storybook/react-vite', stories: [contractStories({ relativeTo: import.meta.dirname }), '../src/**/*.stories.tsx'],
  addons: ['@storybook/addon-a11y'],
  viteFinal: (vite) => ({ ...vite, plugins: [...(vite.plugins ?? []), binding] }),
};
```
```tsx
// .storybook/preview.tsx: decorators
import '../src/styles/index.css';   // your stylesheet: the built Storybook drops the import in `src/index.ts`
(Story) => <UiProvider navigate={() => undefined}><ToastProvider><main><Story /></main></ToastProvider></UiProvider>
```
- `contractStories()` = the folder of the base contracts + a fixed pattern, no path into another package; `relativeTo`: the Vitest add-on finds no story by an absolute path. Of a UI module: `contractStories({ relativeTo: import.meta.dirname, components: import.meta.resolve('@acme/ui-map-contracts/components') })`.
- `Docs/<Name>` in that Storybook: purpose, behaviour, props and events of each component, from its contract.
- Own stories (adapter-only states) in `src/**/*.stories.tsx`.

## 3. Tests: conformance + a11y
- Conformance: `adapter satisfies UiComponents` and every name of `contractNames` is exported (copy `ui-tailwind/src/conformance.test.tsx`; drop its token checks if you style differently).
- A11y: copy `ui-tailwind/src/stories.test.tsx`: it loads `contractStories()` plus your own stories, renders each through `.storybook/preview` and runs axe (WCAG 2.2 AA, no violations).
- In a browser (contrast, focus, look; ADR-0060): each story light and dark, axe and an approved screenshot. In this repository: `vitest.stories.config.ts` + script `test:stories` as in `ui-tailwind`, `node scripts/story-tests.mjs`; elsewhere copy `ui-story-tests/src`.
- `NumberField` never moves a typed number to its limits or step (React Aria: `commitBehavior="validate"`): the schema must see it.
- Per component: behaviour the contract promises (its `@keyboard`, `@a11y` and `@behaviour` tags: [components.md](components.md); `onChange` values) in `<Name>.test.tsx`.

## 4. Size budget
`size-budget.json` + `moderato-size` (`@moderato-dev/size-budget`): ui-tailwind's budget (28 kB script with `"together": true`, 10 kB CSS gzipped) is the bar.

## UI module
A large special (map, Markdown) = two packages; an app without it installs neither (ADR-0060). Example to copy: `src/web/packages/ui-markdown-contracts` + `ui-markdown`.
- Contracts `@acme/ui-map-contracts`: `package.json` has `"moderato": { "uiContracts": true }` and two exports. `.`: the types (`MapProps`). `./components`: one export per contract, nothing else:
```ts
// src/components.ts
export const Map: ComponentType<MapProps> = unboundComponent('Map');   // from '@moderato-dev/ui-contracts'; throws until bound
```
- Text and tags on every contract, as in the base ([ui-and-styling.md](ui-and-styling.md)).
- Implementation `@acme/ui-map-leaflet`: exports `Map`; no library type in a contract. A contract name is used once over all contract packages.
- Stories: beside the contracts, shipped by the contract package (`copy-stories.mjs`); the implementation has the `.storybook` that renders them and the script `test:stories` (test: `scripts/tests/story-tests.test.mjs`); its `vitest.stories.config.ts` names the base adapter in `optimizeDeps.entries`.
- Use the base components (`Link`, `Heading`) through `@moderato-dev/ui-contracts/components`, never an adapter; load a heavy library with `import()` when it is first shown.
- A module that needs it: peer dependency on the contract package, `import { Map } from '@acme/ui-map-contracts/components'`. The app: `combine: [..., '@acme/ui-map-leaflet']`, or an own set with its own `Map`.
