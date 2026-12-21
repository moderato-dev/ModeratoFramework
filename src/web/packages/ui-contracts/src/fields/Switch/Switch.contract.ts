import type { CheckboxProps } from '../Checkbox/Checkbox.contract.js';

export type SwitchProps = Omit<CheckboxProps, 'isIndeterminate'>;
