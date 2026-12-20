import type { CheckboxProps } from '@moderato-dev/ui-contracts';
import { CheckLike } from '../CheckLike.js';

/** Native checkbox (`indeterminate` via the DOM property). */
export function Checkbox(props: CheckboxProps) {
  return <CheckLike props={props} />;
}
