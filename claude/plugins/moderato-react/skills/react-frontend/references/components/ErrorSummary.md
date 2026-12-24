# ErrorSummary

<!-- Generated from src/web/packages/ui-contracts/src/form/ErrorSummary/ErrorSummary.contract.ts: node scripts/component-docs.mjs -->

All errors of a form after a failed submit, above its fields. In a feature: `FormErrorSummary` of the shell, which fills this in.

```tsx
import { ErrorSummary } from '@moderato-dev/ui-contracts/components';

<ErrorSummary
  title="Correct 1 field"
  errors={[{ name: 'name', message: 'Enter an account name.' }]}
/>
```

## Behaviour

- Keyboard: Enter on an error moves the focus to its field.
- Accessibility: `role="alert"` named by `title`; gets the focus, so a screen reader reads it first.
- Shows nothing without errors.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`title` (required)|`string`||What is wrong in one line, e.g. "Correct 2 fields".|
|`errors` (required)|`readonly ErrorSummaryItem[]`||The errors, in the order of the fields.|
|`focusOnChange`|`boolean`|`true`|Takes the focus when it appears or its errors change.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** One error of the form. */
export interface ErrorSummaryItem {
  /** `name` of the field; the item links to it. */
  name: string;
  /** Translated error, the same as at the field. */
  message: string;
}
```
