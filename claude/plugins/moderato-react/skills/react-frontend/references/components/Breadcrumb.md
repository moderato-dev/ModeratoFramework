# Breadcrumb

<!-- Generated from src/web/packages/ui-contracts/src/navigation/Breadcrumb/Breadcrumb.contract.ts: node scripts/component-docs.mjs -->

Shows where the user is, highest level first, and jumps to a sibling on any level: an organisation, a project. The app decides the levels.

```tsx
import { Breadcrumb } from '@moderato-dev/ui-contracts/components';

<Breadcrumb
  testId="units"
  levels={levels}
  options={options}
  selectedId={levels.find((level) => level.id === open.level)?.label ?? ''}
  onSearch={(level, search) => {
    setOpen({ level, search });
  }}
  {...props}
/>
```

## Behaviour

- Keyboard: Enter or Space opens the list of a level; typing searches; Up and Down move; Enter jumps; Escape clears the search text, then closes the list without a jump.
- Accessibility: A named navigation with a list; the last level has `aria-current`. Each button says its kind and name; the active choice is announced while the focus stays in the search field.
- The first and the last level always show; the ones in between when there is room, else behind a button with three dots.
- Takes the room that is left in a row, at least 16rem: put it last in the `navigation` of `AppFrame`, where it gets its own line on a phone.
- One list is open at a time. `onSearch` runs when it opens (with an empty text) and while the user types: load `options` on the server.
- The parts get the test id with `-<level>`, `-<level>-search`, `-<level>-option-<option>` and `-more` behind it.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`levels` (required)|`readonly BreadcrumbLevel[]`||The levels, highest first.|
|`options`|`readonly BreadcrumbOption[]`||The choices of the open list.|
|`selectedId`|`string`||`id` of the option that is the current one of the open level.|
|`isLoading`|`boolean`|`false`|The choices are being loaded.|
|`hasMore`|`boolean`|`false`|There are more choices than shown: the list asks to search.|
|`error`|`string`||Why the choices could not be loaded; shown in the list.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onSearch`|`(levelId: string, search: string) => void`||A list opened, or its search text changed.|
|`onSelect`|`(levelId: string, optionId: string) => void`||The user chose an option; gets the level and the `id` of the option.|

## Types

```ts
/** One level of the breadcrumb. */
export interface BreadcrumbLevel {
  /** Unique in the breadcrumb; given to `onSearch` and `onSelect`. */
  id: string;
  /** Name of the thing on this level: "Studio". */
  label: string;
  /** What the level is: "Project". Screen readers hear it; it also names the list. */
  kind: string;
  /** A short state after the name: "Archived". */
  status?: string;
  /** Opens this page instead of a list. Leave out for a level with a list. */
  href?: string;
}

/** One place to jump to. */
export interface BreadcrumbOption {
  /** Unique in the list; given to `onSelect`. */
  id: string;
  /** Text in the list. */
  label: string;
}
```
