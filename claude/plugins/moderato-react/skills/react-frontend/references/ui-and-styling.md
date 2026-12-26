# UI and styling

## Contracts and adapters
- `@moderato-dev/ui-contracts`: props/events of every component (`contractNames`), layout primitives (`Stack`, `PageHeader`, `Table`, `Form`, `TextField`, …), `UiProvider` (navigation, texts). Features import types and `useToast` from it, components from `@moderato-dev/ui-contracts/components`; never from an adapter.
- Which component, which props: the catalogue [components.md](components.md), then the page of that one component. Both are generated from the contracts; never read the `.d.ts` files or guess a prop.
- `@moderato-dev/ui-tailwind` implements every contract (a test fails when one is missing). Another adapter (client design system) implements the same contracts; a new component starts as a contract + story (in `ui-contracts`) + adapter implementation: [write-a-ui-adapter.md](write-a-ui-adapter.md).
- The contract is the spec (ADR-0060): TSDoc on every component, prop, event and type, defaults in `@defaultValue`; behaviour on the component in `@keyboard`, `@a11y`, `@behaviour` (nothing to say: "None: not interactive."). First sentence = what it is for and which component to take instead. In this repo `node scripts/component-docs.mjs` checks them and writes the catalogue, the pages and the Storybook docs (`Docs/<Name>`).
- Folder rule: family folders, no atomic levels (no atoms/molecules/organisms: no debates about a component's level; ADR-0040). One folder per component, grouped by family (`actions`, `fields`, `form`, `overlays`, `navigation`, `data`, `feedback`, `layout`). `ui-contracts`: `src/<family>/<Name>/<Name>.contract.ts` + `<Name>.stories.tsx`; a family root holds only shared contract types. Adapter: `src/<family>/<Name>/<Name>.tsx` + `<Name>.test.tsx`; a family root holds only its CSS module `<family>.module.css`; a helper used by two components sits in the folder of the one it belongs to. Enforced by `ui-contracts/test/layout.test.ts` and `ui-tailwind/src/conformance.test.tsx`.
- Native HTML first: `<dialog>` (modal), the popover API, `details`, native inputs and radios. React Aria Components only where HTML has no equivalent: date field and calendar, number field, combobox/select, menu, tabs, table, tree, board, modal side panel, toast.

## Binding at build time (ADR-0040)
```ts
// src/web/app/vite.config.ts
moderatoUi({
  combine: ['@moderato-dev/ui-tailwind', '@moderato-dev/ui-map-leaflet', './src/ui/index.ts'],   // base, UI modules, own components: one set
  replace: { Button: './src/ui/Button.tsx' },   // swap one on purpose; the file exports `Button`
  lazy: ['DateField'],                           // heavy and shown on demand: loaded on first render
})
```
- Only the components a page uses are shipped, in `ui-*.js` chunks beside the page chunk (page chunk = page code: ≤ 5 kB). Theming stays at run time: design tokens.
- Required: every contract of `ui-contracts` and of each contract package that the app or a module depends on. Missing: an error in its place in development; the type check and the release build stop, naming the module and the contract. In Vitest: the error in its place.
- The same name in two combined sets is an error: choose one under `replace`.
- `src/ui.gen.ts` (written in development, committed) lets `tsc` check that every contract is filled in with the right props. Outdated (also when `tsc` fails on it): `pnpm build` rewrites it and stops once; build again and commit it. `build` runs `vite build` before `tsc`: keep that order.
- UI module (a large special, e.g. a map; ADR-0060): contract package `ui-<topic>-contracts` + implementation package. A module depends on the contract package only: [write-a-ui-adapter.md](write-a-ui-adapter.md#ui-module).

## UI modules
Optional: an app without one installs and loads nothing of it.
|UI module|Components|For|
|-|-|-|
|`@moderato-dev/ui-markdown-contracts` + `ui-markdown`|`Markdown`, `MarkdownEditor`, `Mermaid`, `TemplateField`, `HtmlPreview`|Text that a user or an AI wrote; safe by default, so never sanitise it yourself or render it as HTML; to write one: `MarkdownEditor` (Markdown stays the value, no library types); a text with fields of the app (`{{ order.number }}`): `TemplateField`, because `MarkdownEditor` rewrites them|

- Feature: the contract package in `peerDependencies`, `import { Markdown } from '@moderato-dev/ui-markdown-contracts/components'`; the implementation in `devDependencies` and in `combine` of its `vitest.config.ts`.
- App: both packages in `dependencies`; the implementation in `combine` of `vite.config.ts`; `import '@moderato-dev/ui-markdown/styles.css'` in `main.tsx`, below that of `ui-tailwind`.
- Images of another site in a text: the app's content security policy blocks them (`Moderato.ServiceDefaults`, CSP).

## Styling rule
Tokens live once in Tailwind's `@theme` (emitted as CSS custom properties); components style BEM-named classes in CSS modules with `@apply` of token-backed utilities or `var(--token)`; TSX never contains utility classes.
```css
/* src/web/packages/ui-tailwind/src/actions/actions.module.css */
@reference '../styles/theme.css';
.button { @apply inline-flex min-h-control items-center justify-center gap-sm rounded-control border-line px-control-x py-control-y text-sm font-medium; }
.button--primary { @apply bg-primary text-text-inverse; }
```
```tsx
// actions/Button/Button.tsx
className={cx(styles.button, styles[`button--${variant}`], size === 'sm' && styles['button--sm'])}
```
- Tokens (`src/styles/theme.css`, `@theme static`, defaults cleared): density (`--spacing-control`, `--spacing-cell-y`, `--gap-md`, …), colour, border, radius, shadow, type. Every colour token is `light-dark(light, dark)`: the system colour scheme by default, `data-color-scheme="light"|"dark"` on `<html>` (set by the shell's `ColorSchemeSelect`) overrides it; a new colour token needs both values. App CSS: `import '@moderato-dev/ui-tailwind/styles.css'` once in `main.tsx`.
- Enforced by tests in `ui-tailwind/src/conformance.test.tsx`: no raw colours or sizes in CSS modules, density, borders and shadows only from named tokens (`px-control-x`, `border-line`, `box-shadow: var(--shadow-raised)`), BEM class names.
- Business code gets layout through primitives and props (`Stack gap`, `Text tone`), never classes or styles, and imports no styling or component library (lint `moderato/no-ui-plumbing`, `.ts` files too).
- Colours that belong together keep their contrast, light and dark (text 4.5, borders and focus 3): tested in the same file; a new pair goes in its list.
- A state that is only a background (pressed, selected) also gets a `forced-colors` rule: a high contrast theme drops backgrounds.

## Styles: the look of an app
|Style|Look|
|-|-|
|`compact`|Businesslike and dense: much on one screen; roomier on a touch screen|
|`warm`|Friendly and spacious, soft round shapes|
|`vivid`|Colourful and modern: white panels on a tinted page|

```ts
// src/web/app/src/main.tsx and src/web/app/account/main.tsx
import '@moderato-dev/ui-tailwind/styles.css';
import '@moderato-dev/ui-tailwind/styles/compact.css';   // one style; without this line the neutral look
import './theme.css';                                    // only to change single tokens; account/main.tsx: '../src/theme.css'
```
```css
/* src/web/app/src/theme.css: tokens on :root, never a class of a component */
:root { --color-primary: light-dark(#0b6e4f, #7ee2b8); --radius-control: 0; }
```
- A style is only token values, light and dark; the order of the imports does not matter. A colour you change yourself: check its contrast (Accessibility).
- A style cannot do it with tokens: add a token to `theme.css` and use it in the component, or report it (`framework-feedback`); never a rule per style.
- Names: `ui-tailwind/src/styles/theme.css`. Same screens in every style: stories `Styles`.

## Layout of a screen
|Part|Component|Brings|
|-|-|-|
|Around every page, once in the app's `Layout.tsx`|`AppFrame`|Header, navigation, `<main>`, "skip to content", side margins, largest width|
|Top of the page|`PageHeader`|The only `h1`, breadcrumbs, actions for the page|
|Space between parts|`Stack` (`lg` between sections, `md` in one, `sm` between buttons)|The only source of space|
|Equal blocks|`Grid` of `Card`s|Columns that wrap on a narrow screen|

- Right by itself, so never set it: line length of `Text` (70 characters), width of a field (32 rem), space inside a `Card` or `Form`.
- A row that may not fit: `Stack direction="row" wrap`.

## Accessibility
- WCAG 2.2 AA is built into the components: labels, `aria-invalid` / `aria-describedby`, focus management (error summary, dialogs), keyboard operation, visible focus.
- Every UI component has stories for every state (loading, error, disabled, long text); the contract stories live in `ui-contracts` and every adapter renders them (`contractStories()`); a jsdom axe test runs over every story (`ui-tailwind/src/stories.test.tsx`), and in Chromium axe and a screenshot, light and dark (`node scripts/story-tests.mjs`); `@storybook/addon-a11y` in Storybook.
- Size budget per package (`size-budget.json`, `moderato-size`): ui-tailwind 28 kB script (its files `together`), 10 kB CSS gzipped.

## Known gaps in `ui-contracts`
None open. Still missing something: build it in the app's own set (`./src/ui`, in `combine`), never as HTML in a feature, and report it (`framework-feedback`).

## Board
```tsx
const move = useMoveStory();   // onSuccess returns invalidateQueries: the promise ends when `cards` has the new place
<Board aria-label={t('storyMap')} columns={activities} rows={releases} cards={cards}
  onMove={move.mutateAsync} canMove={({ columnId }) => columnId !== 'closed'}
  problem={<FormProblem error={move.error} />} />
```
- Never move the card yourself (`onMutate`): the board shows the new place at once and puts the card back when the promise is rejected.
- `canMove` is for the user; the server checks the same rule.
- Send `previousCardId` and `nextCardId`; the server gives the card an order between those two and changes no other card. No room left between them: renumber that one cell.
- Memoise `cards` (`useMemo`, or `select` of the query): only cells with a changed card are drawn again. Measured up to 500 cards; more: filter first.

## Moments
`DateTimeField` takes and gives an ISO instant (what the API sends and expects): bind it to the field, no conversion. It shows the browser's time zone, like `{when, time, short}` in a text. Two of its values compare as text (`endsAt > startsAt` in the schema). Only the day matters: `DateField`.

## i18n (`@moderato-dev/i18n`)
- ICU via FormatJS `intl-messageformat` (ADR-0045); i18next only loads namespaces. Numbers and dates take a type: `{n, number}`, `{d, date}` (FormatJS leaves `{n}` ungrouped; the generated types reject a `Date` in `{d}`). Select keys without `-` (`tooLong`).
- One namespace per package: `defineNamespace('orders', { en: () => import('./locales/en.json', { with: { type: 'json' } }), nl: … })`; the app registers them in `createI18n({ language, namespaces })`; `pickLanguage(supported)` picks the browser's.
- Backend errors (ADR-0045): `formatMessageKey(i18n, messageKey, parameters)` (hook `useMessageKeyFormatter()`; `ProblemView` uses it) searches the namespaces registered in `createI18n` in order, accepts ISO date strings for `date`/`time` arguments, and returns `undefined` for an unknown key, a missing parameter or a message that does not format, so the caller falls back to `detail`, then `title`.
- Base language file `src/locales/en.json` (`"@key"` entries describe messages for translators); `moderato-i18n generate` (or the Vite plugin `moderatoI18n()` from `@moderato-dev/i18n/vite`, in dev and build) writes `messages.gen.ts`: typed keys and ICU parameters, so `t('count', { count })` is checked.
- `moderato-i18n check` fails when `messages.gen.ts` is stale; `moderato-i18n validate --sources src` checks every language against the base (keys, placeholders, ICU, metadata), checks a message whose key a module's `Domain.Shared/locales` also has for forms the backend formats differently (write `{n, number}`, not `{n}`), and reports unused keys. They run in `build` / `lint`; `pnpm lint` builds first, so an out-of-date generated file fails there. Never format a generated file: run its generator.
- Keys built at run time: one dotted prefix per enum in a `t()` template literal (``t(`state.${state}`)``); `moderato-i18n validate` counts every key starting with that prefix (`state.`) as used (only inside `t(`, only a prefix ending in `.`). Navigation labels: `labelKey` + `namespace` on the `NavigationItem` (the layout translates them), not a fixed string.
- Languages: `languages.json` in the app root (base + extra, ADR-0009) is the only list: the web app's `i18n.ts` loads `locales/*.json` with `localeFiles(import.meta.glob(...))` (the glob stays literal for Vite; a file name that is no language fails loudly), the generator writes one file per language (a language without starter texts as a copy of the base), `moderato-i18n` takes its base from it. A new language: `MODERATO_WRITE_LOCALES=1 dotnet test --project tests/<App>.ConventionTests` writes the files and the feature `i18n.ts` loader lines, then translate.
- Backend problems arrive translated (`detail`); frontend texts never repeat backend messages.
- Money: `const { money } = useFormat()` (`@moderato-dev/i18n`), `money(cents, currency)` in the current language; the currency comes from the response, or a named constant (`lib/constants.ts`). Never a local `formatMoney`.
