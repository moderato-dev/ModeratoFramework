import type { CheckboxProps } from '../Checkbox/Checkbox.contract.js';

/**
 * Turns a setting on or off, immediately and without a save button. Saved with a form: `Checkbox`.
 * @keyboard Space turns it on or off.
 * @a11y A native checkbox with `role="switch"`: announced as on or off.
 * @behaviour Controlled: when saving the change fails, give back the old `isSelected` and show the error.
 */
export type SwitchProps = Omit<CheckboxProps, 'isIndeterminate'>;
