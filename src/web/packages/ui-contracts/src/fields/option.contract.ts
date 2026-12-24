/** One choice of a `Select` or `RadioGroup`. */
export interface Option {
  /** Value given to `onChange`; unique, not empty. */
  value: string;
  /** Text the user sees. */
  label: string;
  /** Visible, but cannot be chosen. @defaultValue `false` */
  isDisabled?: boolean;
}
