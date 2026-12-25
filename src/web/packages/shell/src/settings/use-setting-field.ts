import { useShell } from '../context.js';
import type { ShellMessages } from '../messages.js';

// `App`: the default in code or configuration.
type SettingSource = 'App' | 'Platform' | 'Tenant';

/** Where the value of a setting comes from: `SettingOrigin` of `Moderato.Contracts`, as the module's API sends it. */
export interface SettingOrigin {
  /** Who set the value in use. */
  setIn: SettingSource;
  /** Who locked it, so this admin cannot change it; `null` when they can. */
  lockedBy: SettingSource | null;
}

const explain = (
  { setIn, lockedBy }: SettingOrigin,
  help: string | undefined,
  text: ShellMessages['settings'],
): string => {
  // The app has no lock: only a platform or tenant admin has.
  const lock = lockedBy === null || lockedBy === 'App' ? undefined : text[`lockedBy${lockedBy}`];
  return [help, text[`setIn${setIn}`], lock].filter(Boolean).join(' ');
};

/**
 * Explains a field of a settings form: `const setting = useSettingField();` then
 * `<NumberField {...setting(settings.maxSeatsOrigin, t('maxSeats.help'))} …/>`: its help, where its value comes from
 * and, when locked, why it cannot be changed. A `Checkbox`, `Switch`, `Select` or `RadioGroup`: `useSettingChoice`.
 */
export function useSettingField(): (
  origin: SettingOrigin,
  help?: string,
) => { description: string; isReadOnly: boolean } {
  const { settings } = useShell().messages;
  return (origin, help) => ({
    description: explain(origin, help, settings),
    isReadOnly: origin.lockedBy !== null,
  });
}

/** `useSettingField` for a choice: HTML has no read-only checkbox or list, so a locked one is disabled. */
export function useSettingChoice(): (
  origin: SettingOrigin,
  help?: string,
) => { description: string; isDisabled: boolean } {
  const { settings } = useShell().messages;
  return (origin, help) => ({
    description: explain(origin, help, settings),
    isDisabled: origin.lockedBy !== null,
  });
}
