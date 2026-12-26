// Generated from the contracts: node scripts/component-docs.mjs
import type { ComponentDoc } from './contract-docs.js';
import type { ContractName } from './names.js';

export const componentDocs: Record<ContractName, ComponentDoc> = {
  "Button": {
    "text": "Starts an action: save, open a dialog, submit a form. To go to another page: `Link`.",
    "keyboard": [
      "Enter or Space presses it."
    ],
    "a11y": [
      "A native `<button>`; an icon-only one needs `aria-label`. `aria-busy` announces a pending action."
    ],
    "behaviour": [
      "Pending: keeps the focus, ignores presses. Disabled: cannot get the focus.",
      "Takes the focus on the click, not on the press: a field that shows its error on blur moves nothing under the pointer."
    ],
    "props": [
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "Text, or an icon with an `aria-label`.",
        "defaultValue": ""
      },
      {
        "name": "variant",
        "isRequired": false,
        "type": "'primary' | 'secondary' | 'danger' | 'ghost'",
        "text": "`primary`: the main action, one per page or dialog; `danger`: deletes or cannot be undone; `ghost`: least visible.",
        "defaultValue": "`'secondary'`"
      },
      {
        "name": "size",
        "isRequired": false,
        "type": "'sm' | 'md'",
        "text": "`sm` for a button in a card, table row or alert.",
        "defaultValue": "`'md'`"
      },
      {
        "name": "type",
        "isRequired": false,
        "type": "'button' | 'submit' | 'reset'",
        "text": "`submit` for the button that submits its `Form`.",
        "defaultValue": "`'button'`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "The action is not possible now; say why near the button.",
        "defaultValue": "`false`"
      },
      {
        "name": "isPending",
        "isRequired": false,
        "type": "boolean",
        "text": "The action runs: shows progress and ignores presses.",
        "defaultValue": "`false`"
      },
      {
        "name": "aria-label",
        "isRequired": false,
        "type": "string",
        "text": "Accessible name; required when `children` is not text.",
        "defaultValue": ""
      },
      {
        "name": "ref",
        "isRequired": false,
        "type": "Ref<HTMLButtonElement>",
        "text": "The `<button>` element, for example to move the focus to it.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onPress",
        "isRequired": false,
        "type": "() => void",
        "text": "The user pressed the button, by pointer or keyboard. Leave out for `type=\"submit\"`: `Form` has `onSubmit`.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "Link": {
    "text": "Goes to another page of the app or to another site. To start an action: `Button`.",
    "keyboard": [
      "Enter follows the link."
    ],
    "a11y": [
      "A native `<a href>`: the text says where it goes, never \"click here\"."
    ],
    "behaviour": [
      "A plain click navigates inside the app without a page load; a modified click (Ctrl, Shift, middle) does what the browser does."
    ],
    "props": [
      {
        "name": "to",
        "isRequired": true,
        "type": "string",
        "text": "App path (`/accounts/42`), or an absolute URL with `isExternal`.",
        "defaultValue": ""
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "Text that names the target.",
        "defaultValue": ""
      },
      {
        "name": "isExternal",
        "isRequired": false,
        "type": "boolean",
        "text": "Another site: the browser navigates, not the app.",
        "defaultValue": "`false`"
      },
      {
        "name": "variant",
        "isRequired": false,
        "type": "'inline' | 'standalone'",
        "text": "`inline` in running text, `standalone` on its own line.",
        "defaultValue": "`'inline'`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "ToggleButton": {
    "text": "A choice that stays pressed: a seat, bold text, a filter. An action: `Button`; a setting with its own label: `Switch`; yes or no in a form: `Checkbox`.",
    "keyboard": [
      "Enter or Space presses it; in a `ToggleButtonGroup` the arrow keys move between the buttons."
    ],
    "a11y": [
      "A native `<button>` with `aria-pressed`. Keep the same text in both states: the state is announced already."
    ],
    "behaviour": [
      "Controlled. Disabled: cannot get the focus."
    ],
    "props": [
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "Text, or an icon with an `aria-label`.",
        "defaultValue": ""
      },
      {
        "name": "isSelected",
        "isRequired": true,
        "type": "boolean",
        "text": "The button is pressed.",
        "defaultValue": ""
      },
      {
        "name": "size",
        "isRequired": false,
        "type": "'sm' | 'md'",
        "text": "`sm` for many buttons close together.",
        "defaultValue": "`'md'`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be changed now; say why in the text or near the button.",
        "defaultValue": "`false`"
      },
      {
        "name": "aria-label",
        "isRequired": false,
        "type": "string",
        "text": "Accessible name; required when `children` is not text.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onChange",
        "isRequired": true,
        "type": "(isSelected: boolean) => void",
        "text": "The user pressed the button; gets the new state.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "ToggleButtonGroup": {
    "text": "`ToggleButton`s that belong together: a row of seats, text styles, filters. One of a few that is saved with a form: `RadioGroup`.",
    "keyboard": [
      "One stop for Tab, which returns to the button used last; the arrow keys move between the buttons and skip disabled ones."
    ],
    "a11y": [
      "A named `toolbar`."
    ],
    "behaviour": [
      "Holds no state: each button has its own `isSelected`. For one pressed at a time, let `onChange` of a button release the others.",
      "Buttons that do not fit continue on the next line."
    ],
    "props": [
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The `ToggleButton`s.",
        "defaultValue": ""
      },
      {
        "name": "aria-label",
        "isRequired": true,
        "type": "string",
        "text": "Name of the group for a screen reader, e.g. \"Row A\".",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "TextField": {
    "text": "Text on one line, or on more lines with `rows`. A number: `NumberField`; a date: `DateField`.",
    "keyboard": [
      "Enter submits the form; with `rows` it starts a new line."
    ],
    "a11y": [
      "A native `<input>` or `<textarea>` with a label; description and error are linked with `aria-describedby`."
    ],
    "behaviour": [
      "Calls `onChange` at every key. The browser shows no messages of its own: the form schema validates."
    ],
    "props": [
      {
        "name": "value",
        "isRequired": true,
        "type": "string",
        "text": "The text; empty is `''`.",
        "defaultValue": ""
      },
      {
        "name": "type",
        "isRequired": false,
        "type": "'text' | 'email' | 'tel' | 'url' | 'password' | 'search'",
        "text": "Kind of text: decides the phone keyboard and what the browser fills in.",
        "defaultValue": "`'text'`"
      },
      {
        "name": "minLength",
        "isRequired": false,
        "type": "number",
        "text": "Fewest characters; the form schema refuses less.",
        "defaultValue": ""
      },
      {
        "name": "maxLength",
        "isRequired": false,
        "type": "number",
        "text": "Most characters; typing stops there.",
        "defaultValue": ""
      },
      {
        "name": "pattern",
        "isRequired": false,
        "type": "string",
        "text": "Regular expression of the allowed text, one line only; the form schema refuses the rest.",
        "defaultValue": ""
      },
      {
        "name": "autoComplete",
        "isRequired": false,
        "type": "string",
        "text": "What the browser may fill in, e.g. `email` or `new-password` (HTML `autocomplete`).",
        "defaultValue": ""
      },
      {
        "name": "placeholder",
        "isRequired": false,
        "type": "string",
        "text": "Example of the text; never the label or needed help, it goes away while typing.",
        "defaultValue": ""
      },
      {
        "name": "rows",
        "isRequired": false,
        "type": "number",
        "text": "Shows a field of this many lines.",
        "defaultValue": ""
      },
      {
        "name": "inputMode",
        "isRequired": false,
        "type": "'text' | 'numeric' | 'decimal' | 'email' | 'tel' | 'url' | 'search' | 'none'",
        "text": "Phone keyboard when it differs from `type`, e.g. `numeric` for a code.",
        "defaultValue": ""
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "isReadOnly",
        "isRequired": false,
        "type": "boolean",
        "text": "Shows a value that can be read and copied, not changed.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onChange",
        "isRequired": true,
        "type": "(value: string) => void",
        "text": "The text changed; gets the whole text.",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "NumberField": {
    "text": "A number or an amount, written the way the user's language does (`1.234,5`). Digits that are no quantity (IBAN, postal code): `TextField`.",
    "keyboard": [
      "Up and Down change the number by `step`; Home and End go to the limits."
    ],
    "a11y": [
      "A labelled text input that brings up the number keyboard on a phone."
    ],
    "behaviour": [
      "Reads and formats the number when the user leaves the field; a number outside the limits stays as typed, the form schema refuses it."
    ],
    "props": [
      {
        "name": "value",
        "isRequired": true,
        "type": "number | null",
        "text": "The number, or `null` when empty.",
        "defaultValue": ""
      },
      {
        "name": "minValue",
        "isRequired": false,
        "type": "number",
        "text": "Lowest number for the arrow keys; put the limit in the form schema too.",
        "defaultValue": ""
      },
      {
        "name": "maxValue",
        "isRequired": false,
        "type": "number",
        "text": "Highest number for the arrow keys; put the limit in the form schema too.",
        "defaultValue": ""
      },
      {
        "name": "step",
        "isRequired": false,
        "type": "number",
        "text": "How much an arrow key adds; a typed number may lie between two steps.",
        "defaultValue": "`1`"
      },
      {
        "name": "formatOptions",
        "isRequired": false,
        "type": "Intl.NumberFormatOptions",
        "text": "How the number is shown, e.g. `{ style: 'currency', currency: 'EUR' }`.",
        "defaultValue": ""
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "isReadOnly",
        "isRequired": false,
        "type": "boolean",
        "text": "Shows a value that can be read and copied, not changed.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onChange",
        "isRequired": true,
        "type": "(value: number | null) => void",
        "text": "The user entered another number, or emptied the field (`null`).",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "Select": {
    "text": "Choose one of about five to fifteen options from a list that opens. Fewer: `RadioGroup`; a long list to search: `Combobox`.",
    "keyboard": [
      "Up and Down change the choice; typing jumps to an option; Space opens the list."
    ],
    "a11y": [
      "A native `<select>` with a label."
    ],
    "behaviour": [
      "With a `placeholder` the user can go back to no choice (`null`); without one the empty option is gone once something is chosen."
    ],
    "props": [
      {
        "name": "options",
        "isRequired": true,
        "type": "readonly Option[]",
        "text": "The options, in the order shown.",
        "defaultValue": ""
      },
      {
        "name": "value",
        "isRequired": true,
        "type": "string | null",
        "text": "`value` of the chosen option, or `null` for none.",
        "defaultValue": ""
      },
      {
        "name": "placeholder",
        "isRequired": false,
        "type": "string",
        "text": "Text of the empty first option.",
        "defaultValue": ""
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onChange",
        "isRequired": true,
        "type": "(value: string | null) => void",
        "text": "The user chose an option, or the empty one (`null`).",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** One choice of a `Select` or `RadioGroup`. */\nexport interface Option {\n  /** Value given to `onChange`; unique, not empty. */\n  value: string;\n  /** Text the user sees. */\n  label: string;\n  /** Visible, but cannot be chosen. @defaultValue `false` */\n  isDisabled?: boolean;\n}"
    ]
  },
  "Checkbox": {
    "text": "Yes or no that is saved with the form, or one of several choices. Applies immediately: `Switch`; one of a few: `RadioGroup`.",
    "keyboard": [
      "Space checks and unchecks it."
    ],
    "a11y": [
      "A native checkbox with a label; description and error are linked with `aria-describedby`."
    ],
    "behaviour": [
      "Controlled: shows `isSelected`, a click calls `onChange` only."
    ],
    "props": [
      {
        "name": "isSelected",
        "isRequired": true,
        "type": "boolean",
        "text": "Checked or not.",
        "defaultValue": ""
      },
      {
        "name": "isIndeterminate",
        "isRequired": false,
        "type": "boolean",
        "text": "Some of the things below it are checked: shows a dash.",
        "defaultValue": "`false`"
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onChange",
        "isRequired": true,
        "type": "(isSelected: boolean) => void",
        "text": "The user checked or unchecked it; gets the new state.",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "Switch": {
    "text": "Turns a setting on or off, immediately and without a save button. Saved with a form: `Checkbox`.",
    "keyboard": [
      "Space turns it on or off."
    ],
    "a11y": [
      "A native checkbox with `role=\"switch\"`: announced as on or off."
    ],
    "behaviour": [
      "Controlled: when saving the change fails, give back the old `isSelected` and show the error."
    ],
    "props": [
      {
        "name": "isSelected",
        "isRequired": true,
        "type": "boolean",
        "text": "Checked or not.",
        "defaultValue": ""
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onChange",
        "isRequired": true,
        "type": "(isSelected: boolean) => void",
        "text": "The user checked or unchecked it; gets the new state.",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "RadioGroup": {
    "text": "Choose one of two to five options that are all visible. More options: `Select`.",
    "keyboard": [
      "Tab enters the group at the chosen option; arrow keys choose another one."
    ],
    "a11y": [
      "A `radiogroup` named by `label`, with native radios."
    ],
    "behaviour": [
      "Controlled. A chosen option cannot be cleared: add an option for \"none\"."
    ],
    "props": [
      {
        "name": "options",
        "isRequired": true,
        "type": "readonly Option[]",
        "text": "The options, in the order shown.",
        "defaultValue": ""
      },
      {
        "name": "value",
        "isRequired": true,
        "type": "string | null",
        "text": "`value` of the chosen option, or `null` for none yet.",
        "defaultValue": ""
      },
      {
        "name": "orientation",
        "isRequired": false,
        "type": "'horizontal' | 'vertical'",
        "text": "`horizontal` for two or three short options.",
        "defaultValue": "`'vertical'`"
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onChange",
        "isRequired": true,
        "type": "(value: string) => void",
        "text": "The user chose another option; gets its `value`.",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** One choice of a `Select` or `RadioGroup`. */\nexport interface Option {\n  /** Value given to `onChange`; unique, not empty. */\n  value: string;\n  /** Text the user sees. */\n  label: string;\n  /** Visible, but cannot be chosen. @defaultValue `false` */\n  isDisabled?: boolean;\n}"
    ]
  },
  "DateField": {
    "text": "A calendar date without a time, typed or picked from a calendar. With a time: `DateTimeField`.",
    "keyboard": [
      "Typing or Up and Down change the day, month or year; Left and Right move between them. In the calendar: arrow keys move, Enter chooses, Escape closes."
    ],
    "a11y": [
      "A labelled group with one spin button for day, month and year each, in the order of the language."
    ],
    "behaviour": [
      "Changes only with a complete date, or with `null` when it is cleared."
    ],
    "props": [
      {
        "name": "value",
        "isRequired": true,
        "type": "string | null",
        "text": "ISO calendar date `YYYY-MM-DD` (the API format), or `null`.",
        "defaultValue": ""
      },
      {
        "name": "minValue",
        "isRequired": false,
        "type": "string",
        "text": "First date the calendar offers (`YYYY-MM-DD`); put the limit in the form schema too.",
        "defaultValue": ""
      },
      {
        "name": "maxValue",
        "isRequired": false,
        "type": "string",
        "text": "Last date the calendar offers (`YYYY-MM-DD`); put the limit in the form schema too.",
        "defaultValue": ""
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "isReadOnly",
        "isRequired": false,
        "type": "boolean",
        "text": "Shows a value that can be read and copied, not changed.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onChange",
        "isRequired": true,
        "type": "(value: string | null) => void",
        "text": "The user entered a complete date, or cleared it (`null`).",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "DateTimeField": {
    "text": "A moment: a calendar date with a time, typed or picked from a calendar. Only the day: `DateField`.",
    "keyboard": [
      "Typing or Up and Down change the day, month, year, hour or minute; Left and Right move between them. In the calendar: arrow keys move, Enter chooses, Escape closes."
    ],
    "a11y": [
      "A labelled group with one spin button per part, in the order of the language."
    ],
    "behaviour": [
      "Shows and reads the time in the time zone of the browser, with 12 or 24 hours as in the language.",
      "Changes only with a complete date and time, or with `null` when it is cleared. A day chosen in the calendar keeps the time; without one it starts at midnight."
    ],
    "props": [
      {
        "name": "value",
        "isRequired": true,
        "type": "string | null",
        "text": "ISO instant with a zone or offset (`2026-12-10T19:00:00Z`, the API format), or `null`.",
        "defaultValue": ""
      },
      {
        "name": "minValue",
        "isRequired": false,
        "type": "string",
        "text": "First moment the calendar offers (ISO instant); put the limit in the form schema too.",
        "defaultValue": ""
      },
      {
        "name": "maxValue",
        "isRequired": false,
        "type": "string",
        "text": "Last moment the calendar offers (ISO instant); put the limit in the form schema too.",
        "defaultValue": ""
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "isReadOnly",
        "isRequired": false,
        "type": "boolean",
        "text": "Shows a value that can be read and copied, not changed.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onChange",
        "isRequired": true,
        "type": "(value: string | null) => void",
        "text": "The user entered a complete date and time, or cleared it (`null`). Always UTC with milliseconds (`2026-12-10T19:00:00.000Z`), so two values compare as text.",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "Combobox": {
    "text": "Choose one from a long list by typing: a customer, a country. Up to about fifteen choices: `Select`.",
    "keyboard": [
      "Typing searches; Up and Down move through the list; Enter chooses; Escape closes the list."
    ],
    "a11y": [
      "A `combobox` with a `listbox`; the active choice is announced while the focus stays in the field."
    ],
    "behaviour": [
      "The list opens when the field gets the focus and shows `items` as given: filter them in `onInputChange`, on the server for a long list.",
      "Only a choice of the list counts: other text disappears when the user leaves the field, an emptied field gives `null`."
    ],
    "props": [
      {
        "name": "items",
        "isRequired": true,
        "type": "readonly ComboboxItem[]",
        "text": "The choices that match the search text.",
        "defaultValue": ""
      },
      {
        "name": "selectedId",
        "isRequired": true,
        "type": "string | null",
        "text": "`id` of the chosen item, or `null`.",
        "defaultValue": ""
      },
      {
        "name": "inputValue",
        "isRequired": false,
        "type": "string",
        "text": "The search text: controlled, together with `onInputChange`.",
        "defaultValue": ""
      },
      {
        "name": "isLoading",
        "isRequired": false,
        "type": "boolean",
        "text": "The choices are being loaded: the empty list says so.",
        "defaultValue": "`false`"
      },
      {
        "name": "emptyText",
        "isRequired": false,
        "type": "string",
        "text": "Shown in the list when `items` is empty.",
        "defaultValue": ""
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "isReadOnly",
        "isRequired": false,
        "type": "boolean",
        "text": "Shows a value that can be read and copied, not changed.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onSelectionChange",
        "isRequired": true,
        "type": "(id: string | null) => void",
        "text": "The user chose an item, or cleared the field (`null`).",
        "defaultValue": ""
      },
      {
        "name": "onInputChange",
        "isRequired": false,
        "type": "(value: string) => void",
        "text": "The search text changed: load or filter `items`.",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** One choice in the list. */\nexport interface ComboboxItem {\n  /** Value of the choice. */\n  id: string;\n  /** Text in the list, and in the field once chosen. */\n  label: string;\n  /** Second line in the list. */\n  description?: string;\n}"
    ]
  },
  "FileField": {
    "text": "Choose files from the device or drop them, and see how far each one is. In a form: `FileUploadField` of the shell, which uploads them too. Files that are already saved: `FileList`.",
    "keyboard": [
      "Tab reaches the field and the buttons of each file; Enter or Space on the field opens the file picker of the device."
    ],
    "a11y": [
      "A native file input with a visible label; the limits, the description and the error belong to it. A change of state is announced, the percentage is not."
    ],
    "behaviour": [
      "Holds no files itself: it reports what is chosen or dropped, and shows `files`.",
      "Reports every file, also one that `types` or `maxSize` do not allow: dropping skips the filter of the picker, so the caller checks."
    ],
    "props": [
      {
        "name": "files",
        "isRequired": true,
        "type": "readonly FileFieldItem[]",
        "text": "The chosen files, in the order to show them.",
        "defaultValue": ""
      },
      {
        "name": "types",
        "isRequired": false,
        "type": "readonly string[]",
        "text": "Extensions without a dot (`['pdf', 'png']`): shown as a hint and offered by the picker.",
        "defaultValue": ""
      },
      {
        "name": "maxSize",
        "isRequired": false,
        "type": "number",
        "text": "Largest file in bytes, shown as a hint.",
        "defaultValue": ""
      },
      {
        "name": "allowsMultiple",
        "isRequired": false,
        "type": "boolean",
        "text": "Whether more than one file can be chosen.",
        "defaultValue": "`false`"
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "isDisabled",
        "isRequired": false,
        "type": "boolean",
        "text": "Cannot be used now.",
        "defaultValue": "`false`"
      },
      {
        "name": "isReadOnly",
        "isRequired": false,
        "type": "boolean",
        "text": "Shows a value that can be read and copied, not changed.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onSelect",
        "isRequired": true,
        "type": "(files: File[]) => void",
        "text": "The user chose or dropped files; one at most without `allowsMultiple`.",
        "defaultValue": ""
      },
      {
        "name": "onRemove",
        "isRequired": true,
        "type": "(id: string) => void",
        "text": "The user takes a file away, or stops its upload.",
        "defaultValue": ""
      },
      {
        "name": "onRetry",
        "isRequired": false,
        "type": "(id: string) => void",
        "text": "The user wants to try a failed file again.",
        "defaultValue": ""
      },
      {
        "name": "onBlur",
        "isRequired": false,
        "type": "() => void",
        "text": "The user left the field: the moment to validate it.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** How far one chosen file is. */\nexport type FileFieldState = 'uploading' | 'checking' | 'ready' | 'failed';",
      "/** One chosen file. */\nexport interface FileFieldItem {\n  /** Tells the files apart; comes back in `onRemove` and `onRetry`. */\n  id: string;\n  /** File name with its extension. */\n  name: string;\n  /** Size in bytes. */\n  size: number;\n  /** How far it is: sending, waiting for the virus check, usable, or refused. */\n  state: FileFieldState;\n  /** How much is sent, from 0 to 100; only while `uploading`. */\n  progress?: number;\n  /** Translated reason of a `failed` file. */\n  error?: string;\n  /** Whether trying again can help; shows the button for `onRetry`. @defaultValue `false` */\n  canRetry?: boolean;\n  /** Address of a small image of the file; without one its type is shown (`PDF`). */\n  previewUrl?: string;\n}"
    ]
  },
  "Form": {
    "text": "Groups fields with one submit button, with the space between them.",
    "keyboard": [
      "Enter in a one-line field submits."
    ],
    "a11y": [
      "A native `<form>`; with `aria-label` screen readers list it as a form."
    ],
    "behaviour": [
      "Never reloads the page and shows no messages of the browser: validate in `onSubmit`."
    ],
    "props": [
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The fields and a `Button` with `type=\"submit\"`.",
        "defaultValue": ""
      },
      {
        "name": "aria-label",
        "isRequired": false,
        "type": "string",
        "text": "Accessible name of the form.",
        "defaultValue": ""
      },
      {
        "name": "summary",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Shown above the fields: the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onSubmit",
        "isRequired": true,
        "type": "() => void",
        "text": "The user submitted the form, with the button or Enter: validate, then save.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "Field": {
    "text": "Label, help and error around a control that has no field component of its own. First look for one: `TextField`, `Select`, …",
    "keyboard": [
      "None of its own: the control inside decides."
    ],
    "a11y": [
      "Links label, description and error to the control through the attributes it hands over."
    ],
    "behaviour": [
      "Holds no value: the control inside keeps its own `value` and `onChange`."
    ],
    "props": [
      {
        "name": "children",
        "isRequired": true,
        "type": "(control: FieldControlProps) => ReactNode",
        "text": "Renders the control with the attributes it needs.",
        "defaultValue": ""
      },
      {
        "name": "name",
        "isRequired": true,
        "type": "string",
        "text": "Name in the form; also used for the `id` and the link from the `ErrorSummary`.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text above or next to the field, always visible.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Help that stays visible below the field.",
        "defaultValue": ""
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string | undefined",
        "text": "Translated error below the field; sets `aria-invalid`.",
        "defaultValue": ""
      },
      {
        "name": "isRequired",
        "isRequired": false,
        "type": "boolean",
        "text": "Marks the field as required; the form schema does the check.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** Attributes for the custom control inside a `Field`: spread them on it. */\nexport interface FieldControlProps {\n  /** Links the label to the control. */\n  id: string;\n  /** Name in the form. */\n  name: string;\n  /** Links description and error to the control. */\n  'aria-describedby'?: string;\n  /** Set when the field has an error. */\n  'aria-invalid'?: true;\n  /** Set when the field is required. */\n  'aria-required'?: true;\n}"
    ]
  },
  "ErrorSummary": {
    "text": "All errors of a form after a failed submit, above its fields. In a feature: `FormErrorSummary` of the shell, which fills this in.",
    "keyboard": [
      "Enter on an error moves the focus to its field."
    ],
    "a11y": [
      "`role=\"alert\"` named by `title`; gets the focus, so a screen reader reads it first."
    ],
    "behaviour": [
      "Shows nothing without errors."
    ],
    "props": [
      {
        "name": "title",
        "isRequired": true,
        "type": "string",
        "text": "What is wrong in one line, e.g. \"Correct 2 fields\".",
        "defaultValue": ""
      },
      {
        "name": "errors",
        "isRequired": true,
        "type": "readonly ErrorSummaryItem[]",
        "text": "The errors, in the order of the fields.",
        "defaultValue": ""
      },
      {
        "name": "focusOnChange",
        "isRequired": false,
        "type": "boolean",
        "text": "Takes the focus when it appears or its errors change.",
        "defaultValue": "`true`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** One error of the form. */\nexport interface ErrorSummaryItem {\n  /** `name` of the field; the item links to it. */\n  name: string;\n  /** Translated error, the same as at the field. */\n  message: string;\n}"
    ]
  },
  "Dialog": {
    "text": "Asks for a decision or a few fields before the user goes on. Extra information: `Popover`; a long form: a page.",
    "keyboard": [
      "Tab stays inside the dialog; Escape closes it when `isDismissable`."
    ],
    "a11y": [
      "A modal `dialog` named by `title`; the page behind it cannot be reached."
    ],
    "behaviour": [
      "Controlled: Escape, the backdrop and the close button only call `onOpenChange(false)`.",
      "The focus goes into the dialog and returns to the element that opened it."
    ],
    "props": [
      {
        "name": "isOpen",
        "isRequired": true,
        "type": "boolean",
        "text": "Open or closed.",
        "defaultValue": ""
      },
      {
        "name": "title",
        "isRequired": true,
        "type": "string",
        "text": "Heading that says what is asked.",
        "defaultValue": ""
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The content; on the page only while open.",
        "defaultValue": ""
      },
      {
        "name": "actions",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Action buttons, shown last.",
        "defaultValue": ""
      },
      {
        "name": "role",
        "isRequired": false,
        "type": "'dialog' | 'alertdialog'",
        "text": "`alertdialog` for a confirmation that interrupts, e.g. before deleting.",
        "defaultValue": "`'dialog'`"
      },
      {
        "name": "isDismissable",
        "isRequired": false,
        "type": "boolean",
        "text": "Escape, the backdrop and a close button close the dialog.",
        "defaultValue": "`true`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onOpenChange",
        "isRequired": true,
        "type": "(isOpen: boolean) => void",
        "text": "The user wants to close the dialog; gets `false`.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "Popover": {
    "text": "Extra information or a small panel behind a button, without blocking the page. A decision: `Dialog`; actions: `Menu`.",
    "keyboard": [
      "Enter or Space opens and closes it; Escape closes it."
    ],
    "a11y": [
      "A button that tells whether the panel is open; the panel follows it in the tab order."
    ],
    "behaviour": [
      "Closes on a click outside and when a link inside is followed. Never higher than the room in the window: longer content scrolls inside. Keeps its own state: it cannot be opened from code."
    ],
    "props": [
      {
        "name": "trigger",
        "isRequired": true,
        "type": "ReactNode",
        "text": "Text or content of the button.",
        "defaultValue": ""
      },
      {
        "name": "triggerLabel",
        "isRequired": false,
        "type": "string",
        "text": "Accessible name of the button when `trigger` is not text.",
        "defaultValue": ""
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "Content of the panel.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "Menu": {
    "text": "A button that opens a list of actions, for example per record. To choose a value: `Select`.",
    "keyboard": [
      "Enter, Space or Down opens it; arrow keys and typing move to an action; Enter runs it; Escape closes it."
    ],
    "a11y": [
      "A button with a popup and a `menu`; the focus returns to the button."
    ],
    "behaviour": [
      "Closes after an action."
    ],
    "props": [
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Text of the button.",
        "defaultValue": ""
      },
      {
        "name": "items",
        "isRequired": true,
        "type": "readonly MenuItem[]",
        "text": "The actions, in the order shown.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onAction",
        "isRequired": true,
        "type": "(id: string) => void",
        "text": "The user chose an action; gets its `id`.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** One action in the menu. */\nexport interface MenuItem {\n  /** Unique in the menu; given to `onAction`. */\n  id: string;\n  /** Text of the action. */\n  label: string;\n  /** Visible, but cannot be chosen. @defaultValue `false` */\n  isDisabled?: boolean;\n  /** `danger` for an action that deletes. @defaultValue `'neutral'` */\n  tone?: 'neutral' | 'danger';\n}"
    ]
  },
  "Tabs": {
    "text": "Parts of one page of which the user sees one at a time. Other pages: `Link`.",
    "keyboard": [
      "Left and Right choose the previous or next tab; Home and End the first or last; Tab goes to the content."
    ],
    "a11y": [
      "A `tablist` named by `aria-label`; each panel is named by its tab."
    ],
    "behaviour": [
      "Only the chosen content is on the page. Without `selectedId` it starts at the first tab and keeps the choice itself."
    ],
    "props": [
      {
        "name": "aria-label",
        "isRequired": true,
        "type": "string",
        "text": "Accessible name of the row of tabs.",
        "defaultValue": ""
      },
      {
        "name": "tabs",
        "isRequired": true,
        "type": "readonly TabItem[]",
        "text": "The tabs, in the order shown.",
        "defaultValue": ""
      },
      {
        "name": "selectedId",
        "isRequired": false,
        "type": "string",
        "text": "`id` of the chosen tab: controlled, keep it in the URL.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onSelectionChange",
        "isRequired": false,
        "type": "(id: string) => void",
        "text": "The user chose another tab; gets its `id`.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** One tab with its content. */\nexport interface TabItem {\n  /** Unique in the tabs; `selectedId` refers to it. */\n  id: string;\n  /** Text on the tab. */\n  label: string;\n  /** Shown while the tab is chosen. */\n  content: ReactNode;\n  /** Visible, but cannot be chosen. @defaultValue `false` */\n  isDisabled?: boolean;\n}"
    ]
  },
  "Breadcrumb": {
    "text": "Shows where the user is, highest level first, and jumps to a sibling on any level: an organisation, a project. The app decides the levels.",
    "keyboard": [
      "Enter or Space opens the list of a level; typing searches; Up and Down move; Enter jumps; Escape clears the search text, then closes the list without a jump."
    ],
    "a11y": [
      "A named navigation with a list; the last level has `aria-current`. Each button says its kind and name; the active choice is announced while the focus stays in the search field."
    ],
    "behaviour": [
      "The first and the last level always show; the ones in between when there is room, else behind a button with three dots.",
      "Takes the room that is left in a row, at least 16rem: put it last in the `navigation` of `AppFrame`, where it gets its own line on a phone.",
      "One list is open at a time. `onSearch` runs when it opens (with an empty text) and while the user types: load `options` on the server.",
      "The parts get the test id with `-<level>`, `-<level>-search`, `-<level>-option-<option>` and `-more` behind it."
    ],
    "props": [
      {
        "name": "levels",
        "isRequired": true,
        "type": "readonly BreadcrumbLevel[]",
        "text": "The levels, highest first.",
        "defaultValue": ""
      },
      {
        "name": "options",
        "isRequired": false,
        "type": "readonly BreadcrumbOption[]",
        "text": "The choices of the open list.",
        "defaultValue": ""
      },
      {
        "name": "selectedId",
        "isRequired": false,
        "type": "string",
        "text": "`id` of the option that is the current one of the open level.",
        "defaultValue": ""
      },
      {
        "name": "isLoading",
        "isRequired": false,
        "type": "boolean",
        "text": "The choices are being loaded.",
        "defaultValue": "`false`"
      },
      {
        "name": "hasMore",
        "isRequired": false,
        "type": "boolean",
        "text": "There are more choices than shown: the list asks to search.",
        "defaultValue": "`false`"
      },
      {
        "name": "error",
        "isRequired": false,
        "type": "string",
        "text": "Why the choices could not be loaded; shown in the list.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onSearch",
        "isRequired": false,
        "type": "(levelId: string, search: string) => void",
        "text": "A list opened, or its search text changed.",
        "defaultValue": ""
      },
      {
        "name": "onSelect",
        "isRequired": false,
        "type": "(levelId: string, optionId: string) => void",
        "text": "The user chose an option; gets the level and the `id` of the option.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** One level of the breadcrumb. */\nexport interface BreadcrumbLevel {\n  /** Unique in the breadcrumb; given to `onSearch` and `onSelect`. */\n  id: string;\n  /** Name of the thing on this level: \"Studio\". */\n  label: string;\n  /** What the level is: \"Project\". Screen readers hear it; it also names the list. */\n  kind: string;\n  /** A short state after the name: \"Archived\". */\n  status?: string;\n  /** Opens this page instead of a list. Leave out for a level with a list. */\n  href?: string;\n}",
      "/** One place to jump to. */\nexport interface BreadcrumbOption {\n  /** Unique in the list; given to `onSelect`. */\n  id: string;\n  /** Text in the list. */\n  label: string;\n}"
    ]
  },
  "Pagination": {
    "text": "Walks through the pages of a list that the server returns in parts, below its `Table`.",
    "keyboard": [
      "Tab reaches every page button; Enter or Space opens the page."
    ],
    "a11y": [
      "A named navigation; `aria-current=\"page\"` on the current page; the new range is announced."
    ],
    "behaviour": [
      "Shows the first, last, current and neighbouring pages. Keep page and page size in the URL.",
      "The controls get the test id with `-previous`, `-next`, `-page-<n>` and `-page-size` behind it."
    ],
    "props": [
      {
        "name": "page",
        "isRequired": true,
        "type": "number",
        "text": "The current page; the first is 1, as in `PagedResult`.",
        "defaultValue": ""
      },
      {
        "name": "pageSize",
        "isRequired": true,
        "type": "number",
        "text": "Rows per page.",
        "defaultValue": ""
      },
      {
        "name": "totalItems",
        "isRequired": true,
        "type": "number",
        "text": "Rows in the whole list.",
        "defaultValue": ""
      },
      {
        "name": "totalPages",
        "isRequired": true,
        "type": "number",
        "text": "Pages in the whole list.",
        "defaultValue": ""
      },
      {
        "name": "pageSizeOptions",
        "isRequired": false,
        "type": "readonly number[]",
        "text": "The page sizes to choose from.",
        "defaultValue": "`[10, 25, 50, 100]`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onPageChange",
        "isRequired": true,
        "type": "(page: number) => void",
        "text": "The user chose another page; gets its number.",
        "defaultValue": ""
      },
      {
        "name": "onPageSizeChange",
        "isRequired": false,
        "type": "(pageSize: number) => void",
        "text": "The user chose another page size: also go back to page 1. Leave out to hide the choice.",
        "defaultValue": ""
      }
    ],
    "types": []
  },
  "DescriptionList": {
    "text": "Facts about one thing as term and value: the read-only details of a record. Many records: `Table`.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "A native `<dl>`: a screen reader reads each value with its term."
    ],
    "behaviour": [
      "Shows the items in the given order.",
      "A long value without spaces, such as an ID, wraps."
    ],
    "props": [
      {
        "name": "items",
        "isRequired": true,
        "type": "readonly { term: string; description: ReactNode }[]",
        "text": "The facts; each `term` is used once.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "FileList": {
    "text": "Files that are saved, with name, size, small image and download. To add files: `FileField`; nothing yet: `EmptyState`.",
    "keyboard": [
      "Tab reaches the name of each file, which downloads it, and its remove button."
    ],
    "a11y": [
      "A list with a name; each file is a link with its name, the small image is decoration."
    ],
    "behaviour": [
      "Downloads through a normal link: the user stays on the page, and the server checks the access on every click."
    ],
    "props": [
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "What these files are, for screen readers: \"Attachments\".",
        "defaultValue": ""
      },
      {
        "name": "files",
        "isRequired": true,
        "type": "readonly FileListItem[]",
        "text": "The files, in the order to show them.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onRemove",
        "isRequired": false,
        "type": "(id: string) => void",
        "text": "Shows a remove button on each file; the caller asks for confirmation and deletes it.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** One saved file. */\nexport interface FileListItem {\n  /** ID of the file; comes back in `onRemove`. */\n  id: string;\n  /** File name with its extension. */\n  name: string;\n  /** Size in bytes. */\n  size: number;\n  /** Where the browser downloads it: the endpoint of the module that owns the file. */\n  downloadUrl: string;\n  /** Address of a small image of the file; without one its type is shown (`PDF`). */\n  previewUrl?: string;\n}"
    ]
  },
  "QrCode": {
    "text": "A QR code for another device to scan, e.g. to set up an authenticator app. Show the same value as text beside it: not everybody can scan.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "An image named by `label`; dark on white in every theme, so that a camera reads it."
    ],
    "behaviour": [
      "A change of `value` draws a new code; it is not announced."
    ],
    "props": [
      {
        "name": "value",
        "isRequired": true,
        "type": "string",
        "text": "The text in the code, most often an address. Nothing leaves the browser.",
        "defaultValue": ""
      },
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Translated name: what scanning it does.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "Spinner": {
    "text": "A short wait of unknown length: content that loads. A task with known progress: `Progress`; a running action: `Button` with `isPending`.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "`role=\"status\"`: `label` is announced, not shown."
    ],
    "behaviour": [
      "Turns until the caller removes it."
    ],
    "props": [
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "What is loading; read out by screen readers.",
        "defaultValue": ""
      },
      {
        "name": "size",
        "isRequired": false,
        "type": "'sm' | 'md' | 'lg'",
        "text": "`sm` in text, `lg` for a whole page.",
        "defaultValue": "`'md'`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "Progress": {
    "text": "How far a longer task is: an upload, an export. A short wait of unknown length: `Spinner`.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "A native `<progress>` with a visible label."
    ],
    "behaviour": [
      "Without `value` it moves without showing how far the task is."
    ],
    "props": [
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "What is running.",
        "defaultValue": ""
      },
      {
        "name": "value",
        "isRequired": false,
        "type": "number",
        "text": "How far, from 0 to `max`; leave out when unknown.",
        "defaultValue": ""
      },
      {
        "name": "max",
        "isRequired": false,
        "type": "number",
        "text": "The value at which the task is done.",
        "defaultValue": "`100`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "Alert": {
    "text": "A message inside the page that stays: a failure, a warning, a notice. A short confirmation after an action: a toast (`ToastProvider`).",
    "keyboard": [
      "None of its own; buttons in `actions` are in the tab order."
    ],
    "a11y": [
      "`role=\"alert\"` (assertive) or `role=\"status\"` (polite); the text says what is wrong, not only the colour."
    ],
    "behaviour": [
      "Stays until the caller removes it; never takes the focus."
    ],
    "props": [
      {
        "name": "tone",
        "isRequired": true,
        "type": "Exclude<Tone, 'neutral'>",
        "text": "Meaning and colour.",
        "defaultValue": ""
      },
      {
        "name": "title",
        "isRequired": false,
        "type": "string",
        "text": "Short first line.",
        "defaultValue": ""
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The message.",
        "defaultValue": ""
      },
      {
        "name": "actions",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Buttons or links that help to solve it.",
        "defaultValue": ""
      },
      {
        "name": "live",
        "isRequired": false,
        "type": "'polite' | 'assertive' | 'off'",
        "text": "How it is announced: `assertive` interrupts, `off` for a notice that was already there.",
        "defaultValue": "`'assertive'` for danger and warning, `'polite'` for info and success"
      },
      {
        "name": "scrollIntoViewFor",
        "isRequired": false,
        "type": "unknown",
        "text": "The failure this alert answers: each new value scrolls the alert into view, when it is not. For the answer to a button further down the page (`FormProblem` does it).",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** Meaning of a message or status; the adapter gives it a colour. */\nexport type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';"
    ]
  },
  "Badge": {
    "text": "A short category or label next to a name or in a table cell. The status of a record: `StatusBadge`; a message: `Alert`.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "Plain text; the text carries the meaning, the colour only supports it."
    ],
    "behaviour": [
      "A change is not announced."
    ],
    "props": [
      {
        "name": "tone",
        "isRequired": false,
        "type": "Tone",
        "text": "Meaning and colour.",
        "defaultValue": "`'neutral'`"
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "One or two words.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** Meaning of a message or status; the adapter gives it a colour. */\nexport type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';"
    ]
  },
  "StatusBadge": {
    "text": "The status of a record (order, user, document), with the same colour and icon for the same meaning in the whole app. A category or a count: `Badge`.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "Plain text; the icon is hidden from screen readers and the text carries the meaning."
    ],
    "behaviour": [
      "The adapter picks colour and icon by `kind`; a feature keeps one map from its domain states to a `StatusKind`.",
      "A change is not announced."
    ],
    "props": [
      {
        "name": "kind",
        "isRequired": true,
        "type": "StatusKind",
        "text": "What the status means; decides colour and icon.",
        "defaultValue": ""
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The translated name of the status: one or two words.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/**\n * What a status means to the user: `draft` not final yet · `waiting` for someone or something · `running` now · `active`\n * usable now · `done` ended well · `attention` somebody must act · `failed` ended badly · `inactive` no longer in use.\n */\nexport type StatusKind =\n  'draft' | 'waiting' | 'running' | 'active' | 'done' | 'attention' | 'failed' | 'inactive';"
    ]
  },
  "ToastProvider": {
    "text": "The place where toasts appear, once around the app (the shell renders it). Show one: `useToast().show(…)` from `@moderato-dev/ui-contracts`.",
    "keyboard": [
      "F6 moves the focus to the toasts; Tab reaches the dismiss button."
    ],
    "a11y": [
      "A named region; a new toast is announced without taking the focus."
    ],
    "behaviour": [
      "A toast goes away after its `timeout`; the time stops while the pointer or the focus is on it.",
      "For a confirmation, never for something the user must act on: that is an `Alert`."
    ],
    "props": [
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The app.",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** One toast: a short message that goes away by itself. */\nexport interface ToastOptions {\n  /** Meaning and colour. */\n  tone: Exclude<Tone, 'neutral'>;\n  /** What happened, in a few words. */\n  title: string;\n  /** One more sentence. */\n  description?: string;\n  /** Milliseconds; leave out for the default of the adapter; `0` keeps it until dismissed. */\n  timeout?: number;\n}",
      "/** What `useToast()` returns. */\nexport interface ToastApi {\n  /** Shows a toast and returns its id. */\n  show: (toast: ToastOptions) => string;\n  /** Removes a toast before its time. */\n  dismiss: (id: string) => void;\n}",
      "/** Meaning of a message or status; the adapter gives it a colour. */\nexport type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';"
    ]
  },
  "AppFrame": {
    "text": "The frame around every page, once per app in its `Layout`: header with navigation, and the page below it. Inside a page: `PageHeader`, `Stack`, `Card`.",
    "keyboard": [
      "The first Tab shows a \"skip to content\" link; Enter moves the focus to the page."
    ],
    "a11y": [
      "The landmarks `<header>`, a named `<nav>` and the only `<main>`: pages render none of them."
    ],
    "behaviour": [
      "Gives the page its side margins and largest width, so pages set neither. On a narrow screen the header wraps.",
      "The `<nav>` has the test id `navigation`."
    ],
    "props": [
      {
        "name": "navigation",
        "isRequired": true,
        "type": "ReactNode",
        "text": "`Link`s with `variant=\"standalone\"`, from the features the user may use; then a `Breadcrumb`, if the app has one.",
        "defaultValue": ""
      },
      {
        "name": "navigationLabel",
        "isRequired": true,
        "type": "string",
        "text": "Name of the navigation for a screen reader, e.g. \"Main\".",
        "defaultValue": ""
      },
      {
        "name": "actions",
        "isRequired": false,
        "type": "ReactNode",
        "text": "On the other side of the header: who is signed in, sign out, colour scheme.",
        "defaultValue": ""
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The page.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "Stack": {
    "text": "Puts things below or next to each other with equal space: the default for layout. Equal columns: `Grid`.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "No role: screen readers follow the order of the children."
    ],
    "behaviour": [
      "Only the gap makes space: the children have no outer margin."
    ],
    "props": [
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The things to place.",
        "defaultValue": ""
      },
      {
        "name": "direction",
        "isRequired": false,
        "type": "'row' | 'column'",
        "text": "`row` next to each other, `column` below each other.",
        "defaultValue": "`'column'`"
      },
      {
        "name": "gap",
        "isRequired": false,
        "type": "Space",
        "text": "Space between the children.",
        "defaultValue": "`'md'`"
      },
      {
        "name": "align",
        "isRequired": false,
        "type": "'start' | 'center' | 'end' | 'stretch' | 'baseline'",
        "text": "Place across the direction, e.g. `center` for a button next to text.",
        "defaultValue": ""
      },
      {
        "name": "justify",
        "isRequired": false,
        "type": "'start' | 'center' | 'end' | 'between'",
        "text": "Place along the direction; `between` pushes the first and last child to the sides.",
        "defaultValue": ""
      },
      {
        "name": "wrap",
        "isRequired": false,
        "type": "boolean",
        "text": "A row that does not fit continues on the next line.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** Space between things, from none to extra large. */\nexport type Space = 'none' | 'xs' | 'sm' | 'md' | 'lg' | 'xl';"
    ]
  },
  "Grid": {
    "text": "Equal columns, as many as fit: cards, tiles. One row or column: `Stack`; records: `Table`.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "No role: screen readers follow the order of the children."
    ],
    "behaviour": [
      "On a narrow screen the columns wrap down to one; no breakpoints to set."
    ],
    "props": [
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The cells.",
        "defaultValue": ""
      },
      {
        "name": "minColumnWidth",
        "isRequired": false,
        "type": "'sm' | 'md' | 'lg'",
        "text": "Narrowest width of a column before the row wraps.",
        "defaultValue": "`'md'`"
      },
      {
        "name": "gap",
        "isRequired": false,
        "type": "Space",
        "text": "Space between the cells.",
        "defaultValue": "`'md'`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** Space between things, from none to extra large. */\nexport type Space = 'none' | 'xs' | 'sm' | 'md' | 'lg' | 'xl';"
    ]
  },
  "Card": {
    "text": "A framed block of content that belongs together, for example in a `Grid`.",
    "keyboard": [
      "None of its own; the content is in the tab order."
    ],
    "a11y": [
      "With a `title` a named region with a heading; without one a plain block."
    ],
    "behaviour": [
      "The card itself cannot be clicked: put a `Link` or `Button` in it.",
      "A long word in the title wraps."
    ],
    "props": [
      {
        "name": "title",
        "isRequired": false,
        "type": "string",
        "text": "Heading of the card.",
        "defaultValue": ""
      },
      {
        "name": "headingLevel",
        "isRequired": false,
        "type": "CardHeadingLevel",
        "text": "Level of the heading: one below the heading above the card.",
        "defaultValue": "`2`"
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The content.",
        "defaultValue": ""
      },
      {
        "name": "actions",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Buttons or links next to the title.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** Heading levels a card can use. */\nexport type CardHeadingLevel = 2 | 3 | 4;"
    ]
  },
  "Heading": {
    "text": "Heading of a section. The title of the page: `PageHeader`; of a card: `title` of `Card`.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "A native `<h1>` to `<h6>`: screen readers jump between them, so skip no level."
    ],
    "behaviour": [
      "The level decides the size."
    ],
    "props": [
      {
        "name": "level",
        "isRequired": true,
        "type": "HeadingLevel",
        "text": "Level in the page; `1` is the page title.",
        "defaultValue": ""
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The text.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** Heading level: `1` is the page title. */\nexport type HeadingLevel = 1 | 2 | 3 | 4 | 5 | 6;"
    ]
  },
  "Text": {
    "text": "A paragraph. A title: `Heading`; a message that needs attention: `Alert`.",
    "keyboard": [
      "None: not interactive."
    ],
    "a11y": [
      "A native `<p>`; the words carry the meaning, not only the colour."
    ],
    "behaviour": [
      "Long text wraps."
    ],
    "props": [
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The text; may contain a `Link`.",
        "defaultValue": ""
      },
      {
        "name": "tone",
        "isRequired": false,
        "type": "'default' | 'muted' | Exclude<Tone, 'neutral' | 'info'>",
        "text": "Meaning and colour; `muted` for less important text.",
        "defaultValue": "`'default'`"
      },
      {
        "name": "size",
        "isRequired": false,
        "type": "'sm' | 'md' | 'lg'",
        "text": "Size of the letters.",
        "defaultValue": "`'md'`"
      },
      {
        "name": "weight",
        "isRequired": false,
        "type": "'regular' | 'bold'",
        "text": "`bold` for a value that matters most.",
        "defaultValue": "`'regular'`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** Meaning of a message or status; the adapter gives it a colour. */\nexport type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';"
    ]
  },
  "EmptyState": {
    "text": "Shown where a list or table would be when there is nothing yet, with the first step.",
    "keyboard": [
      "None of its own; `action` is in the tab order."
    ],
    "a11y": [
      "Plain text, no heading; not announced."
    ],
    "behaviour": [
      "Not for an error (`Alert`) and not while loading (`Spinner`)."
    ],
    "props": [
      {
        "name": "title",
        "isRequired": true,
        "type": "string",
        "text": "What is missing, e.g. \"No payments yet\".",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "Why, or what will appear here.",
        "defaultValue": ""
      },
      {
        "name": "action",
        "isRequired": false,
        "type": "ReactNode",
        "text": "The first step: a `Button` or `Link`.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "PageHeader": {
    "text": "Top of every page: its title, the way back and the actions for the whole page.",
    "keyboard": [
      "None of its own; breadcrumbs and actions are in the tab order."
    ],
    "a11y": [
      "`title` is the only `<h1>` of the page; the breadcrumbs are a named navigation, the last one has `aria-current=\"page\"`."
    ],
    "behaviour": [
      "The last breadcrumb is the page itself and never a link."
    ],
    "props": [
      {
        "name": "title",
        "isRequired": true,
        "type": "string",
        "text": "The page's `h1`.",
        "defaultValue": ""
      },
      {
        "name": "description",
        "isRequired": false,
        "type": "string",
        "text": "One line below the title.",
        "defaultValue": ""
      },
      {
        "name": "actions",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Buttons or links for the whole page.",
        "defaultValue": ""
      },
      {
        "name": "breadcrumbs",
        "isRequired": false,
        "type": "readonly { label: string; to?: string }[]",
        "text": "The way from the start to this page; `to` is the app path of a step.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": []
  },
  "SectionLayout": {
    "text": "A list of sections with the open one beside it, each section a page with its own address: settings. Parts of one page: `Tabs`; details of a record: `SidePanel`.",
    "keyboard": [
      "Tab goes through the links of the list, then the open section; Enter opens a section."
    ],
    "a11y": [
      "The list is a navigation named by `label`; the open section has `aria-current=\"page\"`."
    ],
    "behaviour": [
      "On a narrow screen: the list alone, or the open section alone with a link back to the list.",
      "Follows its own width, not that of the window."
    ],
    "props": [
      {
        "name": "label",
        "isRequired": true,
        "type": "string",
        "text": "Name of the list; also the text of the link back.",
        "defaultValue": ""
      },
      {
        "name": "items",
        "isRequired": true,
        "type": "readonly SectionItem[]",
        "text": "The sections, in the order they are shown.",
        "defaultValue": ""
      },
      {
        "name": "currentId",
        "isRequired": false,
        "type": "string | undefined",
        "text": "`id` of the open section; none: only the list is open.",
        "defaultValue": ""
      },
      {
        "name": "listTo",
        "isRequired": true,
        "type": "string",
        "text": "App path of the list alone, for the way back on a narrow screen.",
        "defaultValue": ""
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "Content of the open section; without one, a hint beside the list that a narrow screen does not show.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [],
    "types": [
      "/** One section in the list. */\nexport interface SectionItem {\n  /** Unique in the list; ends the test id of its link (`<testId>-<id>`). */\n  id: string;\n  /** Name of the section. */\n  label: string;\n  /** One line below the name: what the user finds there. */\n  description?: string;\n  /** App path of the section. */\n  to: string;\n}"
    ]
  },
  "Table": {
    "text": "Many records of one kind in rows and columns, with filters, sorting, selection and a row action. One record: `DescriptionList`.",
    "keyboard": [
      "Arrow keys move through rows and cells; Space selects a row; Enter runs the row action, or sorts on a column header."
    ],
    "a11y": [
      "The filters are a named group before the grid; clearing them moves the focus to the first field. A grid named by `caption`; `aria-sort` on the sorted column; `aria-busy` while loading."
    ],
    "behaviour": [
      "Shows `rows` in the given order: sorting, filtering and paging happen on the server, with `Pagination` below the table.",
      "No rows while a filter is active: a \"nothing matches\" text instead of `emptyState`.",
      "Wider than its place, e.g. on a phone: the table scrolls sideways, the page does not.",
      "Loading without rows shows a spinner; loading with rows keeps them visible."
    ],
    "props": [
      {
        "name": "caption",
        "isRequired": true,
        "type": "string",
        "text": "Accessible name of the table.",
        "defaultValue": ""
      },
      {
        "name": "columns",
        "isRequired": true,
        "type": "readonly TableColumn<T>[]",
        "text": "The columns, from start to end.",
        "defaultValue": ""
      },
      {
        "name": "rows",
        "isRequired": true,
        "type": "readonly T[]",
        "text": "The rows of this page, already sorted.",
        "defaultValue": ""
      },
      {
        "name": "getRowId",
        "isRequired": true,
        "type": "(row: T) => string",
        "text": "The stable id of a row; selection and row action use it.",
        "defaultValue": ""
      },
      {
        "name": "sort",
        "isRequired": false,
        "type": "TableSort",
        "text": "The current sort: controlled, keep it in the URL.",
        "defaultValue": ""
      },
      {
        "name": "filters",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Fields above the table that narrow its rows: controlled, keep their values in the URL.",
        "defaultValue": ""
      },
      {
        "name": "selectionMode",
        "isRequired": false,
        "type": "'none' | 'single' | 'multiple'",
        "text": "How many rows the user can select; `multiple` adds checkboxes.",
        "defaultValue": "`'none'`"
      },
      {
        "name": "selectedIds",
        "isRequired": false,
        "type": "ReadonlySet<string>",
        "text": "Ids of the selected rows: controlled.",
        "defaultValue": ""
      },
      {
        "name": "isLoading",
        "isRequired": false,
        "type": "boolean",
        "text": "The rows are being loaded.",
        "defaultValue": "`false`"
      },
      {
        "name": "emptyState",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Shown when `rows` is empty, not loading and not filtered: an `EmptyState`.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onSortChange",
        "isRequired": false,
        "type": "(sort: TableSort) => void",
        "text": "The user chose another column or order: load the rows again.",
        "defaultValue": ""
      },
      {
        "name": "onClearFilters",
        "isRequired": false,
        "type": "(() => void) | undefined",
        "text": "The user cleared all filters. Pass it only while a filter is active: with `filters` it shows the button.",
        "defaultValue": ""
      },
      {
        "name": "onSelectionChange",
        "isRequired": false,
        "type": "(ids: ReadonlySet<string>) => void",
        "text": "The user changed the selection; gets all selected ids.",
        "defaultValue": ""
      },
      {
        "name": "onRowAction",
        "isRequired": false,
        "type": "(id: string) => void",
        "text": "The user opened a row (click or Enter); gets its id.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** Order of a sorted column. */\nexport type SortDirection = 'ascending' | 'descending';",
      "/** The sorted column and its order. */\nexport interface TableSort {\n  /** `id` of the column. */\n  column: string;\n  /** Lowest or highest value first. */\n  direction: SortDirection;\n}",
      "/** One column of a table. */\nexport interface TableColumn<T> {\n  /** Unique in the table; `TableSort.column` refers to it. */\n  id: string;\n  /** Text above the column. */\n  header: string;\n  /** Content of the cell for one row. */\n  cell: (row: T) => ReactNode;\n  /** The user can sort on this column. @defaultValue `false` */\n  isSortable?: boolean;\n  /** The column that names the row (screen readers announce it). One per table. @defaultValue `false` */\n  isRowHeader?: boolean;\n  /** `end` for numbers and amounts. @defaultValue `'start'` */\n  align?: 'start' | 'end';\n}"
    ]
  },
  "Board": {
    "text": "Cards in columns, and in rows when given, that move by dragging, by keyboard or through a menu: work by state, a story map. Cards that never move: `Table`, or a `Grid` of `Card`s.",
    "keyboard": [
      "Tab goes from cell to cell, Up and Down from card to card, Enter opens a card. Right reaches its drag button: Enter picks it up, Tab chooses the cell, Up and Down the place, Enter drops it, Escape cancels.",
      "The menu of a card moves it up, down, to another column or to another row, on a phone too."
    ],
    "a11y": [
      "Every cell is a `grid` named by its column and row. While dragging each place is read out; afterwards a status tells where the card landed."
    ],
    "behaviour": [
      "A moved card is in its new place at once. It stays there until the promise of `onMove` settles: then `cards` counts again, so resolve when `cards` has the new place. Rejected: it goes back.",
      "Scrolls inside itself in both directions; the names of the columns and of the row stay visible."
    ],
    "props": [
      {
        "name": "aria-label",
        "isRequired": true,
        "type": "string",
        "text": "Accessible name of the board.",
        "defaultValue": ""
      },
      {
        "name": "columns",
        "isRequired": true,
        "type": "readonly BoardColumn[]",
        "text": "The columns, in the order shown.",
        "defaultValue": ""
      },
      {
        "name": "rows",
        "isRequired": false,
        "type": "readonly BoardRow[]",
        "text": "The rows, in the order shown. Without it the board has columns only.",
        "defaultValue": ""
      },
      {
        "name": "cards",
        "isRequired": true,
        "type": "readonly BoardCard[]",
        "text": "All cards; within a cell in the order of this list. A card of an unknown column or row is not shown. Keep the same objects between renders: only cells with a changed card are drawn again.",
        "defaultValue": ""
      },
      {
        "name": "canMove",
        "isRequired": false,
        "type": "(move: BoardMove) => boolean",
        "text": "The app's rule, asked before a drop and for each menu item; `false` refuses that place. Must be fast and without side effects.",
        "defaultValue": ""
      },
      {
        "name": "problem",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Message of a refused move, above the cards: `<FormProblem error={move.error} />`.",
        "defaultValue": ""
      },
      {
        "name": "foldedRowIds",
        "isRequired": false,
        "type": "ReadonlySet<string>",
        "text": "Ids of the folded rows: controlled. Without it the board keeps them itself.",
        "defaultValue": ""
      },
      {
        "name": "defaultFoldedRowIds",
        "isRequired": false,
        "type": "ReadonlySet<string>",
        "text": "Rows that are folded at the start, when `foldedRowIds` is not given.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onMove",
        "isRequired": false,
        "type": "(move: BoardMove) => Promise<unknown>",
        "text": "The user moved a card. Return the promise of the save (`mutateAsync`). Without it cards do not move.",
        "defaultValue": ""
      },
      {
        "name": "onOpenCard",
        "isRequired": false,
        "type": "(cardId: string) => void",
        "text": "The user opened a card; gets its `id`. Without it a card does not open.",
        "defaultValue": ""
      },
      {
        "name": "onFoldedChange",
        "isRequired": false,
        "type": "(ids: ReadonlySet<string>) => void",
        "text": "The user folded or unfolded a row; gets the ids of all folded rows.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** A column of the board: a state of the work, an activity, a person. */\nexport interface BoardColumn {\n  /** Unique among the columns; the `columnId` of its cards. */\n  id: string;\n  /** The translated name; read out with every place in the column. */\n  label: string;\n  /** Short extra content beside the name: a limit, a `StatusBadge`. The number of cards is already there. Nothing interactive. */\n  detail?: ReactNode;\n}",
      "/** A row across all columns: a release, a person, an epic. It folds. */\nexport interface BoardRow {\n  /** Unique among the rows; the `rowId` of its cards. */\n  id: string;\n  /** The translated name; read out with every place in the row. */\n  label: string;\n  /** Short extra content beside the name. The number of cards is already there. Nothing interactive. */\n  detail?: ReactNode;\n}",
      "/** One card. */\nexport interface BoardCard {\n  /** Unique on the board. */\n  id: string;\n  /** The translated title; typing letters jumps to it. */\n  label: string;\n  /** The column it is in. */\n  columnId: string;\n  /** The row it is in; needed when the board has `rows`. */\n  rowId?: string;\n  /** Extra content under the title: a `StatusBadge`, a name. Nothing interactive. */\n  detail?: ReactNode;\n}",
      "/** The new place of a card: a cell and its neighbours there. Enough to store an order without renumbering the other cards. */\nexport interface BoardMove {\n  /** The card that moves. */\n  cardId: string;\n  /** The column it goes to. */\n  columnId: string;\n  /** The row it goes to; `null` on a board without `rows`. */\n  rowId: string | null;\n  /** The card right above the new place; `null` at the top. */\n  previousCardId: string | null;\n  /** The card right below the new place; `null` at the bottom. */\n  nextCardId: string | null;\n}"
    ]
  },
  "Tree": {
    "text": "Things inside things that open and close: folders, a knowledge base, permissions per module. One level: `Table`, or a `Checkbox` per choice.",
    "keyboard": [
      "Up and Down move; Right opens a group, Left closes it or goes to its parent; Home and End the first or last; letters jump to a label; Space or Enter chooses."
    ],
    "a11y": [
      "A `treegrid` named by `aria-label`, one tab stop; every row tells its level, position and whether it is open."
    ],
    "behaviour": [
      "`multiple` shows checkboxes: a group chooses everything under it and shows a dash when only a part is chosen.",
      "Without `selectionMode` a click on a group opens or closes it.",
      "`isVirtualized` draws only the visible rows, in an area of fixed height that scrolls."
    ],
    "props": [
      {
        "name": "aria-label",
        "isRequired": true,
        "type": "string",
        "text": "Accessible name of the tree.",
        "defaultValue": ""
      },
      {
        "name": "nodes",
        "isRequired": true,
        "type": "readonly TreeNode[]",
        "text": "The items of the first level. Keep the same array between renders: a new one is read again completely.",
        "defaultValue": ""
      },
      {
        "name": "expandedIds",
        "isRequired": false,
        "type": "ReadonlySet<string>",
        "text": "Ids of the open groups: controlled. Without it the tree keeps them itself.",
        "defaultValue": ""
      },
      {
        "name": "defaultExpandedIds",
        "isRequired": false,
        "type": "ReadonlySet<string>",
        "text": "Groups that are open at the start, when `expandedIds` is not given.",
        "defaultValue": ""
      },
      {
        "name": "selectionMode",
        "isRequired": false,
        "type": "'none' | 'single' | 'multiple'",
        "text": "`single`: one item or group, e.g. the page to show. `multiple`: checkboxes.",
        "defaultValue": "`'none'`"
      },
      {
        "name": "selectedIds",
        "isRequired": false,
        "type": "ReadonlySet<string>",
        "text": "Ids of what is chosen: controlled. With `multiple` only items without children; a group follows from them.",
        "defaultValue": ""
      },
      {
        "name": "isVirtualized",
        "isRequired": false,
        "type": "boolean",
        "text": "For trees that can show more than about 200 rows at once; a long label is cut off instead of wrapped.",
        "defaultValue": "`false`"
      },
      {
        "name": "emptyState",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Shown when `nodes` is empty: an `EmptyState`.",
        "defaultValue": ""
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onExpandedChange",
        "isRequired": false,
        "type": "(ids: ReadonlySet<string>) => void",
        "text": "The user opened or closed a group; gets the ids of all open groups.",
        "defaultValue": ""
      },
      {
        "name": "onSelectionChange",
        "isRequired": false,
        "type": "(ids: ReadonlySet<string>) => void",
        "text": "The user changed the selection; gets all chosen ids, in the form of `selectedIds`.",
        "defaultValue": ""
      }
    ],
    "types": [
      "/** One item of a tree; with `children` it is a group. */\nexport interface TreeNode {\n  /** Unique in the whole tree; selection and expansion refer to it. */\n  id: string;\n  /** The translated name; typing letters jumps to it. */\n  label: string;\n  /** Short extra content at the end of the row: a count, a `StatusBadge`. Nothing interactive. */\n  detail?: ReactNode;\n  /** The items under it, in the order shown. None or empty: a plain item. */\n  children?: readonly TreeNode[];\n  /** Visible, but it and everything under it cannot be chosen; it still opens. @defaultValue `false` */\n  isDisabled?: boolean;\n}"
    ]
  },
  "SidePanel": {
    "text": "Details of one thing beside the list or page it comes from. A decision: `Dialog`; details that need the whole page: a page.",
    "keyboard": [
      "Escape in the panel closes it. Modal: Tab stays inside the panel. Not modal: Tab goes through `main` and the panel."
    ],
    "a11y": [
      "Named by `title`. Not modal: a `region`; a new title is announced. Modal: a `dialog`, `main` cannot be reached."
    ],
    "behaviour": [
      "Not modal: `main` and the panel are side by side and both stay usable; on a narrow screen the panel comes below.",
      "Modal: `main` is dimmed and a click outside the panel closes it.",
      "A long word in the title wraps.",
      "Controlled: Escape, the close button and a click outside only call `onOpenChange(false)`.",
      "The focus goes into the panel when the user opens it and returns on closing to where it was, or to the record chosen last. A not modal panel that is open from the start (a deep link) leaves the focus alone."
    ],
    "props": [
      {
        "name": "isOpen",
        "isRequired": true,
        "type": "boolean",
        "text": "Open or closed. Keep it in the URL with `useSidePanel` of the shell, so a link opens the panel too.",
        "defaultValue": ""
      },
      {
        "name": "title",
        "isRequired": true,
        "type": "string",
        "text": "Heading of the panel: the name of the thing shown.",
        "defaultValue": ""
      },
      {
        "name": "main",
        "isRequired": true,
        "type": "ReactNode",
        "text": "The list or page the panel belongs to; always shown.",
        "defaultValue": ""
      },
      {
        "name": "children",
        "isRequired": true,
        "type": "ReactNode",
        "text": "Content of the panel; on the page only while open.",
        "defaultValue": ""
      },
      {
        "name": "actions",
        "isRequired": false,
        "type": "ReactNode",
        "text": "Action buttons, shown last in the panel.",
        "defaultValue": ""
      },
      {
        "name": "isModal",
        "isRequired": false,
        "type": "boolean",
        "text": "`true` when the user must finish or close the panel first, e.g. to edit; `false` to walk through a list.",
        "defaultValue": "`false`"
      },
      {
        "name": "testId",
        "isRequired": false,
        "type": "string",
        "text": "Forwarded to `data-testid` for Playwright (`getByTestId`).",
        "defaultValue": ""
      }
    ],
    "events": [
      {
        "name": "onOpenChange",
        "isRequired": true,
        "type": "(isOpen: boolean) => void",
        "text": "The user wants to close the panel; gets `false`.",
        "defaultValue": ""
      }
    ],
    "types": []
  }
};
