import { useSyncExternalStore } from 'react';

// Feature tests run in jsdom, which has no matchMedia.
const systemScheme = () =>
  typeof matchMedia === 'undefined' ? undefined : matchMedia('(prefers-color-scheme: dark)');

function subscribe(onChange: () => void): () => void {
  const system = systemScheme();
  const observer = new MutationObserver(onChange);
  observer.observe(document.documentElement, { attributeFilter: ['data-color-scheme'] });
  system?.addEventListener('change', onChange);
  return () => {
    observer.disconnect();
    system?.removeEventListener('change', onChange);
  };
}

const isDark = () => {
  const { colorScheme } = document.documentElement.dataset;
  return colorScheme ? colorScheme === 'dark' : (systemScheme()?.matches ?? false);
};

/** Whether the page is dark now: the user's pick (`data-color-scheme` on `<html>`), else the system. */
export const useIsDark = () => useSyncExternalStore(subscribe, isDark, () => false);
