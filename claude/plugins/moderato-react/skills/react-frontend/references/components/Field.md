# Field

<!-- Generated from src/web/packages/ui-contracts/src/form/Field/Field.contract.ts: node scripts/component-docs.mjs -->

Label, help and error around a control that has no field component of its own. First look for one: `TextField`, `Select`, …

```tsx
import { Field } from '@moderato-dev/ui-contracts/components';

<Field
  name="colour"
  label="Card colour"
  description="A custom control gets the label and error wiring."
  error="Pick a colour."
>
  {(control) => <input type="color" defaultValue="#1d4ed8" {...control} />}
</Field>
```

## Behaviour

- Keyboard: None of its own: the control inside decides.
- Accessibility: Links label, description and error to the control through the attributes it hands over.
- Holds no value: the control inside keeps its own `value` and `onChange`.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`children` (required)|`(control: FieldControlProps) => ReactNode`||Renders the control with the attributes it needs.|
|`name` (required)|`string`||Name in the form; also used for the `id` and the link from the `ErrorSummary`.|
|`label` (required)|`string`||Text above or next to the field, always visible.|
|`description`|`string`||Help that stays visible below the field.|
|`error`|`string \| undefined`||Translated error below the field; sets `aria-invalid`.|
|`isRequired`|`boolean`|`false`|Marks the field as required; the form schema does the check.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** Attributes for the custom control inside a `Field`: spread them on it. */
export interface FieldControlProps {
  /** Links the label to the control. */
  id: string;
  /** Name in the form. */
  name: string;
  /** Links description and error to the control. */
  'aria-describedby'?: string;
  /** Set when the field has an error. */
  'aria-invalid'?: true;
  /** Set when the field is required. */
  'aria-required'?: true;
}
```
