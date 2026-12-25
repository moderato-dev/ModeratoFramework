# DateTimeField

<!-- Generated from src/web/packages/ui-contracts/src/fields/DateTimeField/DateTimeField.contract.ts: node scripts/component-docs.mjs -->

A moment: a calendar date with a time, typed or picked from a calendar. Only the day: `DateField`.

```tsx
import { DateTimeField } from '@moderato-dev/ui-contracts/components';

<DateTimeField
  name="starts"
  label="Starts"
  description="The doors open one hour earlier."
  value={v}
  onChange={set}
/>

<DateTimeField
  name="ends"
  label="Ends"
  value={v}
  onChange={set}
  minValue={at('2026-12-10T20:00')}
  isRequired
  error="Enter when it ends."
/>
```

## Behaviour

- Keyboard: Typing or Up and Down change the day, month, year, hour or minute; Left and Right move between them. In the calendar: arrow keys move, Enter chooses, Escape closes.
- Accessibility: A labelled group with one spin button per part, in the order of the language.
- Shows and reads the time in the time zone of the browser, with 12 or 24 hours as in the language.
- Changes only with a complete date and time, or with `null` when it is cleared. A day chosen in the calendar keeps the time; without one it starts at midnight.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`value` (required)|`string \| null`||ISO instant with a zone or offset (`2026-12-10T19:00:00Z`, the API format), or `null`.|
|`minValue`|`string`||First moment the calendar offers (ISO instant); put the limit in the form schema too.|
|`maxValue`|`string`||Last moment the calendar offers (ISO instant); put the limit in the form schema too.|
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
|`onChange` (required)|`(value: string \| null) => void`||The user entered a complete date and time, or cleared it (`null`). Always UTC with milliseconds (`2026-12-10T19:00:00.000Z`), so two values compare as text.|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|
