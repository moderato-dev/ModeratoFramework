# DateField

<!-- Generated from src/web/packages/ui-contracts/src/fields/DateField/DateField.contract.ts: node scripts/component-docs.mjs -->

A calendar date without a time, typed or picked from a calendar. With a time: `DateTimeField`.

```tsx
import { DateField } from '@moderato-dev/ui-contracts/components';

<DateField name="from" label="Start date" value={v} onChange={set} />

<DateField
  name="until"
  label="End date"
  value={v}
  onChange={set}
  minValue="2026-01-01"
  isRequired
  error="Enter an end date."
/>
```

## Behaviour

- Keyboard: Typing or Up and Down change the day, month or year; Left and Right move between them. In the calendar: arrow keys move, Enter chooses, Escape closes.
- Accessibility: A labelled group with one spin button for day, month and year each, in the order of the language.
- Changes only with a complete date, or with `null` when it is cleared.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`value` (required)|`string \| null`||ISO calendar date `YYYY-MM-DD` (the API format), or `null`.|
|`minValue`|`string`||First date the calendar offers (`YYYY-MM-DD`); put the limit in the form schema too.|
|`maxValue`|`string`||Last date the calendar offers (`YYYY-MM-DD`); put the limit in the form schema too.|
|`name` (required)|`string`||Name in the form; also used for the `id` and the link from the `ErrorSummary`.|
|`label` (required)|`string`||Text above or next to the field, always visible.|
|`description`|`string`||Help that stays visible below the field.|
|`error`|`string \| undefined`||Translated error below the field; sets `aria-invalid`.|
|`isRequired`|`boolean`|`false`|Marks the field as required; the form schema does the check.|
|`isDisabled`|`boolean`|`false`|Cannot be used now.|
|`isReadOnly`|`boolean`|`false`|Shows a value that can be read and copied, not changed.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onChange` (required)|`(value: string \| null) => void`||The user entered a complete date, or cleared it (`null`).|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|
