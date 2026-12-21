import type { SwitchProps } from '@moderato-dev/ui-contracts';
import { CheckLike } from '../Checkbox/CheckLike.js';

/** Native checkbox with `role="switch"`: on/off that applies immediately. */
export function Switch(props: SwitchProps) {
  return <CheckLike role="switch" props={props} />;
}
