# Combobox

<!-- Generated from src/web/packages/ui-contracts/src/fields/Combobox/Combobox.contract.ts: node scripts/component-docs.mjs -->

Choose one from a long list by typing: a customer, a country. Up to about fifteen choices: `Select`.

```tsx
import { Combobox } from '@moderato-dev/ui-contracts/components';

<Combobox
  name="customer"
  label="Customer"
  items={items}
  selectedId={selectedId}
  onSelectionChange={setSelectedId}
  inputValue={inputValue}
  onInputChange={setInputValue}
  emptyText="No customers found."
  {...props}
/>
```

## Behaviour

- Keyboard: Typing searches; Up and Down move through the list; Enter chooses; Escape closes the list.
- Accessibility: A `combobox` with a `listbox`; the active choice is announced while the focus stays in the field.
- The list opens when the field gets the focus and shows `items` as given: filter them in `onInputChange`, on the server for a long list.
- Only a choice of the list counts: other text disappears when the user leaves the field, an emptied field gives `null`.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`items` (required)|`readonly ComboboxItem[]`||The choices that match the search text.|
|`selectedId` (required)|`string \| null`||`id` of the chosen item, or `null`.|
|`inputValue`|`string`||The search text: controlled, together with `onInputChange`.|
|`isLoading`|`boolean`|`false`|The choices are being loaded: the empty list says so.|
|`emptyText`|`string`||Shown in the list when `items` is empty.|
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
|`onSelectionChange` (required)|`(id: string \| null) => void`||The user chose an item, or cleared the field (`null`).|
|`onInputChange`|`(value: string) => void`||The search text changed: load or filter `items`.|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|

## Types

```ts
/** One choice in the list. */
export interface ComboboxItem {
  /** Value of the choice. */
  id: string;
  /** Text in the list, and in the field once chosen. */
  label: string;
  /** Second line in the list. */
  description?: string;
}
```
