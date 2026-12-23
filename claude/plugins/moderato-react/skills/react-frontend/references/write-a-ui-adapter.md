# Write a UI adapter

An adapter = one package that implements every `@moderato-dev/ui-contracts` contract (e.g. a client design system). Features do not change. Reference: `src/web/packages/ui-tailwind`.

## 1. Implement the contracts
- One folder per component, in the contract's family folder (no atomic levels: [ui-and-styling.md](ui-and-styling.md), Folder rule): `src/<family>/<Name>/<Name>.tsx` + `<Name>.test.tsx`; styles per family (`src/<family>/<family>.module.css`) or per component.
- Export one object typed `UiComponents`: a missing or wrong contract is a type error:
```ts
// src/index.ts
export const acmeComponents: UiComponents = { Button, Link, TextField /* … every name in contractNames */ };
```
- Props only from the contract; every text arrives translated; forward `testId` to `data-testid`; no business code (lint role `ui-adapter`).
- `Button` takes the focus on the click, never on the mouse press (`preventDefault` on `mousedown`, `focus()` in `click`): leaving a field shows or clears its error, which moves the button and loses the click. Only for a pointer click (`event.detail > 0`): Enter in a field also clicks the submit button and must keep the focus in the field (#437).

## 2. Storybook: the contract stories, rendered by this adapter
The stories live next to the contracts in `ui-contracts`; the adapter only binds itself.
```ts
// .storybook/main.ts
import { contractStories } from '@moderato-dev/ui-contracts/storybook';
export default { framework: '@storybook/react-vite', stories: [contractStories(), '../src/**/*.stories.tsx'], addons: ['@storybook/addon-a11y'] };
```
```tsx
// .storybook/preview.tsx: decorators
(Story) => <UiProvider components={acmeComponents} navigate={() => undefined}><ToastProvider><main><Story /></main></ToastProvider></UiProvider>
```
- `contractStories()` = the package's own folder + a fixed pattern: nothing passed in, no path into another package.
- Own stories (adapter-only states) in `src/**/*.stories.tsx`.

## 3. Tests: conformance + a11y
- Conformance: `Object.keys(acmeComponents)` equals `contractNames` (copy `ui-tailwind/src/conformance.test.tsx`; drop its token checks if you style differently).
- A11y: copy `ui-tailwind/src/stories.test.tsx`: it loads `contractStories()` plus your own stories, renders each through `.storybook/preview` and runs axe (WCAG 2.2 AA, no violations).
- Per component: behaviour the contract promises (keyboard, focus, `aria-invalid`, `onChange` values) in `<Name>.test.tsx`.

## 4. Size budget
`size-budget.json` + `moderato-size` (`@moderato-dev/size-budget`): ui-tailwind's budget (12 kB script, 8 kB CSS gzipped) is the bar. The app passes the adapter to `startApp({ components })`.
