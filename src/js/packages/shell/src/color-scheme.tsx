import { Select } from '@moderato/ui-contracts';
import { useSyncExternalStore } from 'react';
import { useShell } from './context.js';

/** `system` follows `prefers-color-scheme`; the design tokens hold a light and a dark value (`light-dark()`). */
export type ColorScheme = 'light' | 'dark' | 'system';

const storageKey = 'moderato.colorScheme';
const changeEvent = 'moderato:color-scheme';

function storedColorScheme(): ColorScheme {
  try {
    const value = localStorage.getItem(storageKey);
    return value === 'light' || value === 'dark' ? value : 'system';
  } catch {
    return 'system';
  }
}

/** Sets `data-color-scheme` on `<html>` (none for `system`); `startApp` applies the remembered pick before rendering. */
export function applyColorScheme(colorScheme: ColorScheme = storedColorScheme()): void {
  const root = document.documentElement;
  if (colorScheme === 'system') delete root.dataset.colorScheme;
  else root.dataset.colorScheme = colorScheme;
}

function setColorScheme(colorScheme: ColorScheme): void {
  try {
    if (colorScheme === 'system') localStorage.removeItem(storageKey);
    else localStorage.setItem(storageKey, colorScheme);
  } catch {
    // Storage blocked: the pick lasts for this page only.
  }
  applyColorScheme(colorScheme);
  window.dispatchEvent(new Event(changeEvent));
}

function subscribe(onChange: () => void): () => void {
  const onStorage = (e: StorageEvent) => {
    if (e.key !== storageKey) return;
    applyColorScheme();
    onChange();
  };
  window.addEventListener('storage', onStorage);
  window.addEventListener(changeEvent, onChange);
  return () => {
    window.removeEventListener('storage', onStorage);
    window.removeEventListener(changeEvent, onChange);
  };
}

/** The user's colour scheme, remembered per browser and kept in sync across tabs. */
export function useColorScheme(): { colorScheme: ColorScheme; setColorScheme: (colorScheme: ColorScheme) => void } {
  const colorScheme = useSyncExternalStore(subscribe, storedColorScheme, () => 'system' as const);
  return { colorScheme, setColorScheme };
}

/** The shell's switch between system, light and dark; place it in the app's layout. */
export function ColorSchemeSelect() {
  const text = useShell().messages.colorScheme;
  const { colorScheme, setColorScheme } = useColorScheme();
  return (
    <Select
      name="colorScheme"
      label={text.label}
      options={[
        { value: 'system', label: text.system },
        { value: 'light', label: text.light },
        { value: 'dark', label: text.dark },
      ]}
      value={colorScheme}
      onChange={(value) => {
        setColorScheme(value === 'light' || value === 'dark' ? value : 'system');
      }}
    />
  );
}
