# StatusBadge

<!-- Generated from src/web/packages/ui-contracts/src/feedback/StatusBadge/StatusBadge.contract.ts: node scripts/component-docs.mjs -->

The status of a record (order, user, document), with the same colour and icon for the same meaning in the whole app. A category or a count: `Badge`.

```tsx
import { StatusBadge } from '@moderato-dev/ui-contracts/components';

<StatusBadge kind="active">On sale</StatusBadge>

<StatusBadge key={kind} kind={kind as StatusKind}>
  {text}
</StatusBadge>
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: Plain text; the icon is hidden from screen readers and the text carries the meaning.
- The adapter picks colour and icon by `kind`; a feature keeps one map from its domain states to a `StatusKind`.
- A change is not announced.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`kind` (required)|`StatusKind`||What the status means; decides colour and icon.|
|`children` (required)|`ReactNode`||The translated name of the status: one or two words.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/**
 * What a status means to the user, whatever it is called in the domain: `draft` not final yet · `waiting` for someone or
 * something · `running` now · `active` usable now · `done` ended well · `attention` somebody must act · `failed` ended
 * badly · `inactive` no longer in use.
 */
export type StatusKind =
  'draft' | 'waiting' | 'running' | 'active' | 'done' | 'attention' | 'failed' | 'inactive';
```
